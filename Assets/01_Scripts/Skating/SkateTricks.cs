using UnityEngine;

namespace Flowstate.Skating
{
    public enum SkateGrab { None, Indy, Melon, Nose, Tail }
    public enum SkateTrickFamily { Standard, Flip, Spin, Grab }

    public readonly struct SkateAirPose
    {
        public readonly float Flip, Spin, Pitch, BodyYaw, Duration;
        public readonly SkateGrab Grab;

        public SkateAirPose(float flip, float spin, float pitch, float bodyYaw, SkateGrab grab, float duration)
        {
            Flip = flip;
            Spin = spin;
            Pitch = pitch;
            BodyYaw = bodyYaw;
            Grab = grab;
            Duration = duration;
        }
    }

    public readonly struct SkateContactPose
    {
        public readonly float Pitch, Yaw, Contact, Roll;

        public SkateContactPose(float pitch, float yaw, float contact, float roll)
        {
            Pitch = pitch;
            Yaw = yaw;
            Contact = contact;
            Roll = roll;
        }
    }

    public static class SkateTricks
    {
        public static SkateAirPose Get(SkateAirTrick trick) => trick switch
        {
            SkateAirTrick.Kickflip => new SkateAirPose(360, 0, 0, 0, SkateGrab.None, 0.55f),
            SkateAirTrick.ThreeSixtyFlip => new SkateAirPose(360, -360, 0, 0, SkateGrab.None, 0.68f),
            SkateAirTrick.Heelflip => new SkateAirPose(-360, 0, 0, 0, SkateGrab.None, 0.55f),
            SkateAirTrick.ThreeSixtyShoveIt => new SkateAirPose(0, -360, 0, 0, SkateGrab.None, 0.55f),
            SkateAirTrick.VarialKickflip => new SkateAirPose(360, -180, 0, 0, SkateGrab.None, 0.55f),
            SkateAirTrick.Impossible => new SkateAirPose(0, 0, 360, 0, SkateGrab.None, 0.6f),
            SkateAirTrick.Nollie => new SkateAirPose(0, 0, 0, 0, SkateGrab.None, 0.55f),
            SkateAirTrick.BunnyHop => new SkateAirPose(0, 0, 0, 0, SkateGrab.None, 0.55f),
            SkateAirTrick.PopShuvIt => new SkateAirPose(0, -180, 0, 0, SkateGrab.None, 0.55f),
            SkateAirTrick.FrontsideShuvIt => new SkateAirPose(0, 180, 0, 0, SkateGrab.None, 0.55f),
            SkateAirTrick.VarialHeelflip => new SkateAirPose(-360, 180, 0, 0, SkateGrab.None, 0.55f),
            SkateAirTrick.Hardflip => new SkateAirPose(360, 180, 0, 0, SkateGrab.None, 0.55f),
            SkateAirTrick.InwardHeelflip => new SkateAirPose(-360, -180, 0, 0, SkateGrab.None, 0.55f),
            SkateAirTrick.Frontside180 => new SkateAirPose(0, 180, 0, 180, SkateGrab.None, 0.55f),
            SkateAirTrick.Backside180 => new SkateAirPose(0, -180, 0, -180, SkateGrab.None, 0.55f),
            SkateAirTrick.Frontside360 => new SkateAirPose(0, 360, 0, 360, SkateGrab.None, 0.55f),
            SkateAirTrick.Backside360 => new SkateAirPose(0, -360, 0, -360, SkateGrab.None, 0.55f),
            SkateAirTrick.Bigflip => new SkateAirPose(360, -540, 0, -180, SkateGrab.None, 0.55f),
            SkateAirTrick.Indy => new SkateAirPose(0, 0, 0, 0, SkateGrab.Indy, 0.55f),
            SkateAirTrick.Melon => new SkateAirPose(0, 0, 0, 0, SkateGrab.Melon, 0.55f),
            SkateAirTrick.Nosegrab => new SkateAirPose(0, 0, 0, 0, SkateGrab.Nose, 0.55f),
            SkateAirTrick.Tailgrab => new SkateAirPose(0, 0, 0, 0, SkateGrab.Tail, 0.55f),
            _ => default
        };

        public static SkateContactPose Get(SkateBalanceTrick trick) => trick switch
        {
            SkateBalanceTrick.TailManual => new SkateContactPose(-13, 0, -0.62f, 0),
            SkateBalanceTrick.NoseManual => new SkateContactPose(12, 0, 0.62f, 0),
            SkateBalanceTrick.Crooked => new SkateContactPose(8, -27, 0.62f, -6),
            SkateBalanceTrick.Boardslide => new SkateContactPose(0, 78, 0f, 0),
            SkateBalanceTrick.FiftyFifty => new SkateContactPose(0, 0, 0f, 0),
            SkateBalanceTrick.FiveO => new SkateContactPose(-13, 0, -0.62f, 0),
            SkateBalanceTrick.Nosegrind => new SkateContactPose(13, 0, 0.62f, 0),
            SkateBalanceTrick.Smith => new SkateContactPose(9, 19, -0.62f, 8),
            SkateBalanceTrick.Feeble => new SkateContactPose(9, -19, -0.62f, -8),
            SkateBalanceTrick.Lipslide => new SkateContactPose(0, -88, 0f, 0),
            SkateBalanceTrick.Noseslide => new SkateContactPose(7, 85, 0.8f, 0),
            SkateBalanceTrick.Tailslide => new SkateContactPose(-7, -85, -0.8f, 0),
            SkateBalanceTrick.Bluntslide => new SkateContactPose(-35, 80, -0.82f, 5),
            _ => default
        };

        static readonly SkateAirTrick[] Flips = {
            SkateAirTrick.Nollie, SkateAirTrick.VarialHeelflip, SkateAirTrick.Hardflip, SkateAirTrick.FrontsideShuvIt,
            SkateAirTrick.BunnyHop, SkateAirTrick.PopShuvIt, SkateAirTrick.InwardHeelflip, SkateAirTrick.Heelflip
        };
        static readonly SkateAirTrick[] Spins = {
            SkateAirTrick.Frontside360, SkateAirTrick.Bigflip, SkateAirTrick.Frontside180, SkateAirTrick.ThreeSixtyFlip,
            SkateAirTrick.Backside360, SkateAirTrick.ThreeSixtyShoveIt, SkateAirTrick.Backside180, SkateAirTrick.VarialKickflip
        };
        static readonly SkateAirTrick[] Grabs = {
            SkateAirTrick.Nosegrab, SkateAirTrick.Indy, SkateAirTrick.Indy, SkateAirTrick.Tailgrab,
            SkateAirTrick.Tailgrab, SkateAirTrick.Melon, SkateAirTrick.Melon, SkateAirTrick.Nosegrab
        };
        static readonly SkateBalanceTrick[] TruckPoses = {
            SkateBalanceTrick.Nosegrind, SkateBalanceTrick.Crooked, SkateBalanceTrick.Smith, SkateBalanceTrick.FiveO,
            SkateBalanceTrick.FiveO, SkateBalanceTrick.Feeble, SkateBalanceTrick.Feeble, SkateBalanceTrick.Nosegrind
        };
        static readonly SkateBalanceTrick[] SlidePoses = {
            SkateBalanceTrick.Boardslide, SkateBalanceTrick.Lipslide, SkateBalanceTrick.Lipslide, SkateBalanceTrick.Bluntslide,
            SkateBalanceTrick.Tailslide, SkateBalanceTrick.Bluntslide, SkateBalanceTrick.Boardslide, SkateBalanceTrick.Noseslide
        };

        static int Sector(Vector2 axes) =>
            Mathf.RoundToInt(Mathf.Atan2(axes.x, axes.y) * Mathf.Rad2Deg / 45f) & 7;

        public static SkateAirTrick SelectAir(SkateTrickFamily family, Vector2 axes)
        {
            bool centered = axes.sqrMagnitude < 0.20f;
            int slot = Sector(axes);
            return family switch
            {
                SkateTrickFamily.Flip => centered ? SkateAirTrick.Kickflip : Flips[slot],
                SkateTrickFamily.Spin => centered ? SkateAirTrick.Frontside180 : Spins[slot],
                SkateTrickFamily.Grab => centered ? SkateAirTrick.Indy : Grabs[slot],
                _ => axes.x < -0.45f ? SkateAirTrick.VarialKickflip :
                    axes.x > 0.45f ? SkateAirTrick.Impossible : SkateAirTrick.None
            };
        }

        public static SkateBalanceTrick SelectRail(bool slide, Vector2 axes)
        {
            if (axes.sqrMagnitude < 0.20f) return slide ? SkateBalanceTrick.Boardslide : SkateBalanceTrick.Crooked;
            return (slide ? SlidePoses : TruckPoses)[Sector(axes)];
        }

        public static bool IsManual(SkateBalanceTrick trick) =>
            trick == SkateBalanceTrick.TailManual || trick == SkateBalanceTrick.NoseManual;
    }
}
