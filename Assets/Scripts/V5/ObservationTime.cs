using UnityEngine;

namespace PuzzleApple.V5
{
    // Lights, observation and sound effects follow slow motion even during a "no move" freeze.
    internal static class ObservationTime
    {
        internal static float Rate { get; private set; } = 1;
        internal static float DeltaTime => Time.unscaledDeltaTime * Rate;
        static double realAtChange, gameAtChange;
        internal static double Now => gameAtChange + (Time.unscaledTimeAsDouble - realAtChange) * Rate;
        static AudioSource[] voices;
        static float[] pitches;

        internal static void SetRate(float rate)
        {
            if (Rate == rate) return;
            if (Rate == 1)
            {
                var sources = Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                voices = System.Array.FindAll(sources, source =>
                    !source.TryGetComponent<Playground.SessionAudio>(out var music) || !music.OwnsVoice(source));
                pitches = new float[voices.Length];
                for (int i = 0; i < voices.Length; i++) pitches[i] = voices[i].pitch;
            }
            gameAtChange = Now;
            realAtChange = Time.unscaledTimeAsDouble;
            Rate = rate;
            for (int i = 0; i < voices.Length; i++)
                if (voices[i]) voices[i].pitch = pitches[i] * rate;
            if (rate == 1) { voices = null; pitches = null; }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            SetRate(1);
            realAtChange = gameAtChange = 0;
        }
    }
}
