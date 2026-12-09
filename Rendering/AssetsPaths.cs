namespace PTICA.Rendering;

public static class AssetPaths
{
    public const string Root = "Assets";
    public const string TexturesRoot = Root + "/Textures";
    public const string ModelsRoot = Root + "/Models";
    public const string AudioRoot = Root + "/Audio";
    public const string FontsRoot = Root + "/Fonts";

    public static class Player
    {
        public const string Idle0 = TexturesRoot + "/Player/idle_0.png";
        public const string Idle1 = TexturesRoot + "/Player/idle_1.png";
        public const string Walk0 = TexturesRoot + "/Player/walk_0.png";
        public const string Walk1 = TexturesRoot + "/Player/walk_1.png";
        public const string Walk2 = TexturesRoot + "/Player/walk_2.png";
    }

    public static class Environment
    {
        public const string Ground = TexturesRoot + "/Environment/gr.png";
    }

    public static class UI
    {

    }

    public static class Audio
    {
        public const string MenuMusic = AudioRoot + "/menu_music.mp3";
        public const string ShopMusic = AudioRoot + "/10 Shop.mp3";
        public const string BattleMusic = AudioRoot + "/11 Battle.mp3";
        public const string Wipe = AudioRoot + "/wipe.wav";
        public const string Success = AudioRoot + "/success.wav";
        public const string Penalty = AudioRoot + "/penalty.wav";
        public const string GameOver = AudioRoot + "/game_over.wav";
    }

    public static class Models
    {
        public const string Cashbox_m = ModelsRoot + "/cashbox.obj";
        public const string Cashbox_t = ModelsRoot + "/cashbox.png";
    }
}
