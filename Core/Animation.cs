namespace PTICA.Core;

// Класс Animation: хранит кадры и скорость анимации.
public sealed class Animation
{
    public string Name { get; }
    public int[] FrameTextureIds { get; }
    public float FrameDuration { get; }
    public bool Loop { get; }

    // Функция Animation: выполняет значимую функцию компонента.
    public Animation(string name, int[] frames, float frameDuration, bool loop = true)
    {
        Name = name;
        FrameTextureIds = frames;
        FrameDuration = frameDuration;
        Loop = loop;
    }
}
