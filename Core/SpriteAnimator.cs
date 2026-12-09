namespace PTICA.Core;

// Класс SpriteAnimator: управляет сменой кадров анимации.
public sealed class SpriteAnimator
{
    private Animation _current;
    private float _time;
    private int _frame;

    // Функция SpriteAnimator: выполняет значимую функцию компонента.
    public SpriteAnimator(Animation initial) => _current = initial;

    public int CurrentTextureId => _current.FrameTextureIds[_frame];
    public Animation Current => _current;

    // Функция Play: выполняет значимую функцию компонента.
    public void Play(Animation anim, bool restart = false)
    {
        if (ReferenceEquals(_current, anim) && !restart) return;
        _current = anim;
        _time = 0f;
        _frame = 0;
    }

    // Функция Update: обновляет состояние за кадр.
    public void Update(float dt)
    {
        if (_current.FrameTextureIds.Length <= 1) return;
        _time += dt;
        while (_time >= _current.FrameDuration)
        {
            _time -= _current.FrameDuration;
            _frame++;
            if (_frame >= _current.FrameTextureIds.Length)
                _frame = _current.Loop ? 0 : _current.FrameTextureIds.Length - 1;
        }
    }
}
