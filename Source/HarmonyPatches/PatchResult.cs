// Robots Rework.
namespace AIRobot
{
    /// <summary>What an optional patch or integration really did at startup.</summary>
    public enum PatchState
    {
        /// <summary>In effect.</summary>
        Applied,

        /// <summary>The mod or expansion it is for is not loaded. Nothing to do.</summary>
        Absent,

        /// <summary>Its target exists, but only a reduced form is in effect, usually the unpatched behaviour.</summary>
        FellBack,

        /// <summary>Its target exists, but the patch could not be applied.</summary>
        Failed
    }

    /// <summary>State of one patch with a short detail: the missing mod, or what went wrong.</summary>
    public readonly struct PatchResult
    {
        public readonly PatchState State;

        public readonly string Detail;

        private PatchResult(PatchState state, string detail)
        {
            State = state;
            Detail = detail;
        }

        public static PatchResult Applied => new PatchResult(PatchState.Applied, null);

        public static PatchResult AppliedWith(string detail) => new PatchResult(PatchState.Applied, detail);

        public static PatchResult Absent(string mod) => new PatchResult(PatchState.Absent, mod);

        public static PatchResult FellBack(string problem) => new PatchResult(PatchState.FellBack, problem);

        public static PatchResult Failed(string problem) => new PatchResult(PatchState.Failed, problem);
    }
}
