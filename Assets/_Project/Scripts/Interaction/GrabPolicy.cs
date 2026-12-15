namespace HollowMall.Interaction
{
    public enum GrabberKind
    {
        MonkeyHand,
        MonsterHand
    }

    public enum GrabbableKind
    {
        WorldProp,
        MonkeyBody,
        MonkeyLimb,
        MonsterBody,
        Ragdoll
    }

    /// <summary>
    /// Single source of truth for who may grab what.
    /// Rules: the monster can grab monkeys and props.
    /// Monkeys can grab props/world only - never other monkeys, never the monster.
    /// </summary>
    public static class GrabPolicy
    {
        public static bool CanGrab(GrabberKind grabber, GrabbableKind target)
        {
            return grabber switch
            {
                GrabberKind.MonsterHand => target is GrabbableKind.WorldProp
                    or GrabbableKind.MonkeyBody
                    or GrabbableKind.MonkeyLimb
                    or GrabbableKind.Ragdoll,
                GrabberKind.MonkeyHand => target == GrabbableKind.WorldProp,
                _ => false
            };
        }
    }
}
