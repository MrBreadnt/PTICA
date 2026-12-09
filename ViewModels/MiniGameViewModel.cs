using PTICA.Core;
using PTICA.Rendering;

namespace PTICA.ViewModels;

// Класс MiniGameAsyncState: основной элемент проекта.
public enum MiniGameAsyncState { Loading, Playing, Exiting }

// Класс MiniGameViewModel: базовое состояние и цикл миниигры.
public abstract class MiniGameViewModel
{
    public event Action<bool>? Finished;
    public AssetManager? Assets { get; set; }
    public AudioManager? Audio { get; set; }

    public MiniGameAsyncState AsyncState { get; protected set; } = MiniGameAsyncState.Loading;
    public float OverlayProgress { get; protected set; }

    protected bool _pendingResult;

    // Функция Finish: завершает миниигру.
    protected void Finish(bool success)
    {
        if (AsyncState == MiniGameAsyncState.Exiting) return;
        _pendingResult = success;
        AsyncState = MiniGameAsyncState.Exiting;
    }

    // Функция SetOffset: задаёт смещение интерфейса.
    public void SetOffset(float offsetY) => OverlayOffsetY = offsetY;

    protected float OverlayOffsetY { get; private set; }

    // Функция PrepareAsync: единообразно загружает и готовит миниигру.
    public async Task PrepareAsync()
    {
        AsyncState = MiniGameAsyncState.Loading;
        await PrepareCoreAsync();
        if (AsyncState == MiniGameAsyncState.Loading)
            AsyncState = MiniGameAsyncState.Playing;
    }

    // Функция PrepareCoreAsync: выполняет подготовку конкретной миниигры.
    protected abstract Task PrepareCoreAsync();
    // Функция Update: обновляет состояние за кадр.
    public abstract void Update(float dt, InputState input, int width, int height);
    // Функция Render: формирует вывод кадра.
    public abstract void Render(Renderer r, int width, int height, FontAtlas font);

    // Функция TickAnimation: продвигает анимацию перехода.
    public void TickAnimation(float dt, int screenHeight)
    {
        if (AsyncState == MiniGameAsyncState.Loading)
        {
            OverlayProgress = 0f;
            return;
        }

        if (AsyncState == MiniGameAsyncState.Playing)
            OverlayProgress = MathF.Min(1f, OverlayProgress + dt * 4f);

        if (AsyncState == MiniGameAsyncState.Exiting)
        {
            OverlayProgress = MathF.Max(0f, OverlayProgress - dt * 4f);
            if (OverlayProgress <= 0f)
                Finished?.Invoke(_pendingResult);
        }
    }
}
