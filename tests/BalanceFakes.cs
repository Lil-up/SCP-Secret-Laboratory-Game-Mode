using UnityEngine;
namespace CustomPlayerEffects { class MovementBoost : Effect {} }
namespace PlayerRoles.PlayableScps.Scp939
{
    enum Scp939DamageType { None, Claw, LungeTarget, LungeSecondary }
    class Scp939DamageHandler : PlayerStatsSystem.DamageHandlerBase
    {
        public float Damage {get;set;}
        public Scp939DamageType Scp939DamageType {get;set;}
    }
}
namespace PlayerRoles.FirstPersonControl
{
    class FpcStandardRoleBase { public FirstPersonMovementModule FpcModule = new(); }
    class FpcStateProcessor
    {
        readonly AnimationCurve _regenerationOverTime = new(new Keyframe {value=.1f, inTangent=.2f, outTangent=.3f});
        internal AnimationCurve Curve => _regenerationOverTime;
    }
}
namespace UnityEngine
{
    struct Keyframe { public float value, inTangent, outTangent; }
    class AnimationCurve(params Keyframe[] points)
    {
        public int preWrapMode {get;set;}
        public int postWrapMode {get;set;}
        public Keyframe[] keys => (Keyframe[])points.Clone();
    }
}
