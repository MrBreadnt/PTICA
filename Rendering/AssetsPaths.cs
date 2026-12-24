namespace PTICA.Rendering;

public static class AssetPaths
{
    public const string Root = "Assets";
    public const string SpritesRoot = Root + "/Sprites";
    public const string AudioRoot = Root + "/Audio";
    public const string FontsRoot = Root + "/Fonts";

    public static class Player
    {
        public const string Idle0 = SpritesRoot + "/Characters/idle_0.png";
        public const string Idle1 = SpritesRoot + "/Characters/idle_1.png";
        public const string Walk0 = SpritesRoot + "/Characters/walk_0.png";
        public const string Walk1 = SpritesRoot + "/Characters/walk_1.png";
        public const string Walk2 = SpritesRoot + "/Characters/walk_2.png";
    }

    public static class Environment
    {
        public const string Ground = SpritesRoot + "/Environment/ground.png";
    }

    public static class Audio
    {
        public const string ShopMusic = AudioRoot + "/10 Shop.mp3";
        public const string BattleMusic = AudioRoot + "/11 Battle.mp3";
        public const string Wipe = AudioRoot + "/wipe.wav";
        public const string Success = AudioRoot + "/success.wav";
        public const string Penalty = AudioRoot + "/penalty.wav";
        public const string GameOver = AudioRoot + "/game_over.wav";
        public const string InvalidAction = AudioRoot + "/gravel1.mp3";
        public const string Action = AudioRoot + "/wood4.mp3";
        public const string MiniGameTransition = AudioRoot + "/in.mp3";
        public const string Scan = AudioRoot + "/beep.mp3";
    }

    public static class Props
    {
        public const string Cashbox = SpritesRoot + "/Props/cashbox.png";
        public const string Box = SpritesRoot + "/Props/box.png";
        public const string Scanner = SpritesRoot + "/Props/scaner.png";
    }
}
