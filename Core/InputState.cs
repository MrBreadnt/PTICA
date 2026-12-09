using System.Windows.Input;

namespace PTICA.Core;

// Класс InputState: текущее состояние клавиатуры и мыши.
public sealed class InputState
{
    private readonly HashSet<Key> _keys = new();
    private readonly HashSet<Key> _justPressed = new();

    public float MouseX, MouseY;
    public bool MouseLeft, MouseLeftPressed;
    public bool MouseRight, MouseRightPressed;

    // Функция IsDown: выполняет значимую функцию компонента.
    public bool IsDown(Key k) => _keys.Contains(k);
    // Функция WasPressed: выполняет значимую функцию компонента.
    public bool WasPressed(Key k) => _justPressed.Contains(k);

    // Функция KeyDown: выполняет значимую функцию компонента.
    public void KeyDown(Key k) { if (_keys.Add(k)) _justPressed.Add(k); }
    // Функция KeyUp: выполняет значимую функцию компонента.
    public void KeyUp(Key k) => _keys.Remove(k);

    // Функция MouseDown: выполняет значимую функцию компонента.
    public void MouseDown(bool left)
    {
        if (left) { MouseLeft = true; MouseLeftPressed = true; }
        else { MouseRight = true; MouseRightPressed = true; }
    }

    // Функция MouseUp: выполняет значимую функцию компонента.
    public void MouseUp(bool left)
    {
        if (left) MouseLeft = false; else MouseRight = false;
    }

    // Функция MouseMove: выполняет значимую функцию компонента.
    public void MouseMove(float x, float y) { MouseX = x; MouseY = y; }

    // Функция EndFrame: выполняет значимую функцию компонента.
    public void EndFrame()
    {
        _justPressed.Clear();
        MouseLeftPressed = false;
        MouseRightPressed = false;
    }

    // Функция Reset: выполняет значимую функцию компонента.
    public void Reset()
    {
        _keys.Clear();
        _justPressed.Clear();
        MouseLeft = MouseLeftPressed = false;
        MouseRight = MouseRightPressed = false;
    }
}
