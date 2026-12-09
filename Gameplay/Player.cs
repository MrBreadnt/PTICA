using System.Windows.Input;
using PTICA.Core;

namespace PTICA.Gameplay;

// Класс Player: персонаж и его перемещение.
public sealed class Player
{
    public float X, Z;
    public float Speed = 5f;

    public Animation IdleAnim { get; }
    public Animation WalkAnim { get; }
    public SpriteAnimator Animator { get; }

    // Функция Player: выполняет значимую функцию компонента.
    public Player(Animation idle, Animation walk)
    {
        IdleAnim = idle;
        WalkAnim = walk;
        Animator = new SpriteAnimator(idle);
    }

    // Функция Update: обновляет состояние за кадр.
    public void Update(float dt, InputState input, float worldHalf, Func<float, float, (float, float)>? resolve = null)
    {
        float dx = 0, dz = 0;
        if (input.IsDown(Key.A)) dx -= 1;
        if (input.IsDown(Key.D)) dx += 1;
        if (input.IsDown(Key.W)) dz -= 1;
        if (input.IsDown(Key.S)) dz += 1;

        bool moving = dx != 0 || dz != 0;
        if (moving)
        {
            float len = MathF.Sqrt(dx * dx + dz * dz);
            float nx = X + dx / len * Speed * dt;
            float nz = Z + dz / len * Speed * dt;

            if (resolve != null) (nx, nz) = resolve(nx, nz);

            X = Math.Clamp(nx, -worldHalf, worldHalf);
            Z = Math.Clamp(nz, -worldHalf, worldHalf);
            Animator.Play(WalkAnim);
        }
        else
        {
            Animator.Play(IdleAnim);
        }

        Animator.Update(dt);
    }
}
