using System.Collections.Generic;

namespace PuzzleApple.V5
{
    public enum ProgressEvent { TutorialExitCleared }

    // Milestones last for this world session. A boundary's current opening remains live state.
    public sealed class WorldProgress
    {
        readonly HashSet<ProgressEvent> occurred = new HashSet<ProgressEvent>();
        public bool Has(ProgressEvent milestone) => occurred.Contains(milestone);
        public void Record(ProgressEvent milestone) => occurred.Add(milestone);
    }
}
