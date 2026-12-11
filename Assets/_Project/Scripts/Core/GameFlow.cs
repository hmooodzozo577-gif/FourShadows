namespace FourShadows.Core
{
    // Scene names of the Release 1 flow (brief 7.2):
    // Boot -> Title -> MainMenu -> Cutscene_Opening -> L1_Forest -> (level clear) -> EndOfDemo -> Credits.
    // L0_Gym is the test map from M1; it is reached from the main menu in development builds only.
    public static class GameFlow
    {
        public const string Boot = "Boot";
        public const string Title = "Title";
        public const string MainMenu = "MainMenu";
        public const string CutsceneOpening = "Cutscene_Opening";
        public const string Gym = "L0_Gym";
        public const string Forest = "L1_Forest";
        public const string EndOfDemo = "EndOfDemo";
        public const string Credits = "Credits";
    }
}
