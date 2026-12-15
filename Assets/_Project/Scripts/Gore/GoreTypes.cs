namespace HollowMall.Gore
{
    /// <summary>Rippable body parts. Head = death, everything else is survivable.</summary>
    public enum LimbId
    {
        Head,
        Jaw,
        LeftArm,
        RightArm,
        LeftLeg,
        RightLeg
    }

    /// <summary>Sound event ids for the gore audio director.</summary>
    public enum GoreEvent
    {
        ArmRip,
        LegRip,
        HeadRip,
        TorsoSplit,
        JawRip,
        BoneSnap
    }
}
