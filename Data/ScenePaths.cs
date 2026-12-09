using System.IO;

namespace PTICA.Data;

// Класс ScenePaths: хранит пути к файлам сцен.
public static class ScenePaths
{
    public const string Root = "Assets/Scenes";
    public const string Default = Root + "/default.json";

    // Функция Full: формирует полный путь.
    public static string Full(string relative) =>
        Path.Combine(AppContext.BaseDirectory, relative);

    // Функция Exists: проверяет наличие файла сцены.
    public static bool Exists(string relative) =>
        File.Exists(Full(relative));

    // Функция EnsureRoot: создаёт корневую папку.
    public static void EnsureRoot()
    {
        var dir = Path.Combine(AppContext.BaseDirectory, Root);
        Directory.CreateDirectory(dir);
    }
}
