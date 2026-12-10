using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using PuzzleApple.V5;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Advertisement;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Enumeration;
using Windows.Foundation;
using Windows.Storage.Streams;

internal sealed class Sphere : IDisposable
{
    static readonly Guid ServiceId = new Guid("0000ff0f-0000-1000-8000-00805f9b34fb");
    static readonly Guid ColorId = new Guid("0000fffc-0000-1000-8000-00805f9b34fb");
    internal static readonly byte[] White = { 255, 0, 0, 0 }, Dark = new byte[4];
    readonly BluetoothLEDevice device;
    GattDeviceService service;
    GattCharacteristic color;
    GattWriteOption writeOption;

    Sphere(BluetoothLEDevice device) { this.device = device; }
    internal bool Connected { get { return device.ConnectionStatus == BluetoothConnectionStatus.Connected; } }
    internal string Name { get { return device.Name; } }

    static T Wait<T>(IAsyncOperation<T> operation)
    {
        var done = new TaskCompletionSource<bool>();
        operation.Completed = (op, status) => done.TrySetResult(true);
        if (!done.Task.Wait(TimeSpan.FromSeconds(12)))
        {
            operation.Cancel();
            throw new TimeoutException("Windows Bluetooth request timed out.");
        }
        return operation.GetResults();
    }

    static bool SphereName(string name)
    {
        return name != null && (name.IndexOf("BTL301W", StringComparison.OrdinalIgnoreCase) >= 0 ||
            (name.IndexOf("PLAYBULB", StringComparison.OrdinalIgnoreCase) >= 0 &&
             name.IndexOf("sphere", StringComparison.OrdinalIgnoreCase) >= 0));
    }

    static BluetoothLEDevice Scan()
    {
        var found = new TaskCompletionSource<ulong>();
        var watcher = new BluetoothLEAdvertisementWatcher { ScanningMode = BluetoothLEScanningMode.Active };
        watcher.Received += (source, packet) => {
            if (SphereName(packet.Advertisement.LocalName) || packet.Advertisement.ServiceUuids.Contains(ServiceId))
                found.TrySetResult(packet.BluetoothAddress);
        };
        watcher.Stopped += (source, status) => {
            if (status.Error != BluetoothError.Success)
                found.TrySetException(new IOException("Bluetooth scan stopped: " + status.Error));
        };
        watcher.Start();
        try
        {
            if (Task.WaitAny(new Task[] { found.Task }, 9000) < 0)
                throw new IOException("No advertising PLAYBULB Sphere found. Check power and Bluetooth range.");
            return Wait(BluetoothLEDevice.FromBluetoothAddressAsync(found.Task.GetAwaiter().GetResult()));
        }
        finally { watcher.Stop(); }
    }

    internal static Sphere Open()
    {
        var adapter = Wait(BluetoothAdapter.GetDefaultAsync());
        if (adapter == null || !adapter.IsCentralRoleSupported)
            throw new IOException("No accessible Windows Bluetooth LE central adapter.");
        // A connected lamp may no longer advertise. Try Windows' known devices first.
        var known = Wait(DeviceInformation.FindAllAsync(BluetoothLEDevice.GetDeviceSelector()));
        Exception knownError = null;
        foreach (var info in known.Where(i => SphereName(i.Name)))
        {
            try { return Open(Wait(BluetoothLEDevice.FromIdAsync(info.Id))); }
            catch (Exception error) { knownError = error; }
        }
        try { return Open(Scan()); }
        catch (Exception error)
        {
            if (knownError == null) throw;
            throw new IOException("Known Sphere: " + knownError.Message + " Scan: " + error.Message);
        }
    }

    static Sphere Open(BluetoothLEDevice device)
    {
        if (device == null) throw new IOException("Windows could not open the Sphere.");
        var lamp = new Sphere(device);
        try
        {
            var services = Wait(device.GetGattServicesForUuidAsync(ServiceId, BluetoothCacheMode.Uncached));
            Check(services.Status, "Discover FF0F");
            lamp.service = services.Services.FirstOrDefault();
            if (lamp.service == null) throw new IOException("Sphere service FF0F missing.");
            var chars = Wait(lamp.service.GetCharacteristicsForUuidAsync(ColorId, BluetoothCacheMode.Uncached));
            Check(chars.Status, "Discover FFFC");
            lamp.color = chars.Characteristics.FirstOrDefault();
            if (lamp.color == null) throw new IOException("Sphere color characteristic FFFC missing.");
            var props = lamp.color.CharacteristicProperties;
            if (props.HasFlag(GattCharacteristicProperties.WriteWithoutResponse)) lamp.writeOption = GattWriteOption.WriteWithoutResponse;
            else if (props.HasFlag(GattCharacteristicProperties.Write)) lamp.writeOption = GattWriteOption.WriteWithResponse;
            else throw new IOException("Sphere color characteristic is read-only.");
            return lamp;
        }
        catch { lamp.Dispose(); throw; }
    }

    static void Check(GattCommunicationStatus status, string operation)
    {
        if (status != GattCommunicationStatus.Success) throw new IOException(operation + ": " + status);
    }

    internal byte[] Read()
    {
        var result = Wait(color.ReadValueAsync(BluetoothCacheMode.Uncached));
        Check(result.Status, "Read FFFC");
        if (result.Value.Length != 4) throw new IOException("Expected four WRGB channels.");
        using (var reader = DataReader.FromBuffer(result.Value))
        {
            var bytes = new byte[4];
            reader.ReadBytes(bytes);
            return bytes;
        }
    }

    internal void Write(byte[] channels)
    {
        using (var writer = new DataWriter())
        {
            writer.WriteBytes(channels);
            Check(Wait(color.WriteValueAsync(writer.DetachBuffer(), writeOption)), "Write FFFC");
        }
    }

    internal int Fade(byte[] from, byte[] to, int milliseconds, Func<bool> interrupted, Stopwatch clock = null)
    {
        if (from.SequenceEqual(to)) return 0;
        const double frameMs = 1000.0 / 60;
        bool on = to.Any(value => value != 0);
        float level = on ? 0f : 1f, target = on ? 1f : 0f;
        var frame = (byte[])from.Clone();
        double sampledAt = 0;
        int writes = 0;
        if (clock == null) clock = Stopwatch.StartNew();
        while (level != target && !interrupted())
        {
            // Use elapsed time even when a GATT write takes longer than a frame.
            double now = clock.Elapsed.TotalMilliseconds;
            while (sampledAt < now && level != target)
            {
                double dt = Math.Min(frameMs, now - sampledAt);
                level = LampFadeCurve.AdvanceLevel(level, target, (float)(dt / milliseconds));
                sampledAt += dt;
            }
            double emission = LampFadeCurve.Emission(level);
            double blend = on ? emission : 1 - emission;
            bool changed = false;
            for (int i = 0; i < frame.Length; i++)
            {
                byte value = (byte)Math.Round(from[i] + (to[i] - from[i]) * blend);
                changed |= frame[i] != value;
                frame[i] = value;
            }
            if (changed) { Write(frame); writes++; }
            if (level == target) break;
            double nextFrame = (Math.Floor(now / frameMs) + 1) * frameMs;
            int waitMs = (int)Math.Ceiling(nextFrame - clock.Elapsed.TotalMilliseconds);
            if (waitMs > 0) Thread.Sleep(waitMs);
        }
        return writes;
    }

    public void Dispose()
    {
        if (service != null) service.Dispose();
        device.Dispose();
    }
}
