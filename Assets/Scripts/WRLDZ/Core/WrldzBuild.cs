using UnityEngine;

namespace WRLDZ.Core
{
    /// <summary>
    /// Human-visible proof the owner's Unity Hub folder is current.
    /// Bump Stamp when shipping overlay/engine drops they need to re-Add.
    /// </summary>
    public static class WrldzBuild
    {
        public const string Stamp = "DRAW-HAND-DISK-1222";
        public const string Line =
            "[WRLDZ] BUILD " + Stamp + " · left arm Two Bone IK draws a card from the disk · if missing, Hub opened an old folder";

        public static void Log() => Debug.Log(Line);
    }
}
