namespace WapisChalo.MultiCharacter
{
    public enum CharacterId
    {
        Tanvi = 0,
        Baba = 1,
        Aai = 2,
        Aaji = 3,
        Chinu = 4
    }

    public enum StoryStopId
    {
        HighwayJam = 0,
        DevgaonSixLoop = 1,
        JackfruitFirstStop = 2,
        LanternWomanFour = 3,
        PunctureStop = 4,
        FinalJackfruitClearing = 5
    }

    public enum PlayerControlMode
    {
        OnFootFree,
        SeatedPaused,
        SeatedStoryLive
    }

    public enum StartBehavior
    {
        FreeRoamAtFirstStop,
        SeatedPausedAtCurrentPhase,
        SeatedStoryLive
    }
}
