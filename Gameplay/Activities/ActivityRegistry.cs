using PTICA.Data;

namespace PTICA.Gameplay.Activities;

// Класс ActivityRegistry: регистрация типов игровых активностей.
public sealed class ActivityRegistry
{
    private readonly Dictionary<string, Func<ActivitySpawnData, ActivityRuntime>> _factories = new();

    // Функция Register: регистрирует фабрику.
    public void Register(string typeId, Func<ActivitySpawnData, ActivityRuntime> factory)
        => _factories[typeId] = factory;

    // Функция Create: создаёт экземпляр.
    public ActivityRuntime Create(ActivitySpawnData point)
    {
        if (!_factories.TryGetValue(point.ActivityTypeId, out var f))
            throw new InvalidOperationException(
                $"Unknown activity type '{point.ActivityTypeId}'. " +
                $"Registered: {string.Join(", ", _factories.Keys)}");
        return f(point);
    }

    public IReadOnlyCollection<string> RegisteredIds => _factories.Keys;
}
