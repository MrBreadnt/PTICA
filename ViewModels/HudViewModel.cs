using System.Windows.Input;
using PTICA.Core;
using PTICA.Data;
using ReactiveUI;

namespace PTICA.ViewModels;

// Класс HudViewModel: данные подсказок и рейтинга HUD.
public sealed class HudViewModel : ReactiveObject
{
    public ICommand SubmitScoreCommand { get; }
    public event Action<string>? ScoreSubmitted;

    private readonly Dictionary<string, int> _goalTargets = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _goalProgress = new(StringComparer.Ordinal);

    public HudViewModel()
    {
        SubmitScoreCommand = new RelayCommand(
            () =>
            {
                if (IsScoreSubmitted) return;
                var name = string.IsNullOrWhiteSpace(PlayerName)
                    ? "Аноним"
                    : PlayerName.Trim();
                IsScoreSubmitted = true;
                ScoreSubmitted?.Invoke(name);
            },
            () => IsShiftSuccess && !IsScoreSubmitted);
    }

    private string _hint = "";
    public string Hint
    {
        get => _hint;
        set => this.RaiseAndSetIfChanged(ref _hint, value);
    }

    private float _rating = 10f;
    public float Rating
    {
        get => _rating;
        set
        {
            this.RaiseAndSetIfChanged(ref _rating, value);
            this.RaisePropertyChanged(nameof(RatingStars));
            this.RaisePropertyChanged(nameof(RatingText));
        }
    }

    public string RatingStars
    {
        get
        {
            int full = (int)MathF.Floor(_rating);
            var s = new char[10];
            for (int i = 0; i < 10; i++) s[i] = i < full ? '★' : '☆';
            return new string(s);
        }
    }

    public string RatingText => $"{_rating:F1}";

    private string _gameOverText = "";
    public string GameOverText
    {
        get => _gameOverText;
        set => this.RaiseAndSetIfChanged(ref _gameOverText, value);
    }

    private int _score;
    public int Score
    {
        get => _score;
        set => this.RaiseAndSetIfChanged(ref _score, value);
    }

    private string _playerName = "Аноним";
    public string PlayerName
    {
        get => _playerName;
        set => this.RaiseAndSetIfChanged(ref _playerName, value);
    }

    private bool _isShiftSuccess;
    public bool IsShiftSuccess
    {
        get => _isShiftSuccess;
        set
        {
            this.RaiseAndSetIfChanged(ref _isShiftSuccess, value);
            (SubmitScoreCommand as RelayCommand)?.RaiseCanExecuteChanged();
        }
    }

    private bool _isScoreSubmitted;
    public bool IsScoreSubmitted
    {
        get => _isScoreSubmitted;
        set
        {
            this.RaiseAndSetIfChanged(ref _isScoreSubmitted, value);
            (SubmitScoreCommand as RelayCommand)?.RaiseCanExecuteChanged();
        }
    }

    public string DirtGoalText => GetGoalText("dirt", "Уборка грязи");
    public string ShelfGoalText => GetGoalText("shelf_sorting", "Сортировка полок");
    public string CheckoutGoalText => GetGoalText("checkout", "Обслуживание кассы");

    public void SetShiftGoals(IReadOnlyDictionary<string, int> targets)
    {
        _goalTargets.Clear();
        _goalProgress.Clear();
        foreach (var goal in targets)
        {
            _goalTargets[goal.Key] = goal.Value;
            _goalProgress[goal.Key] = 0;
        }
        RaiseGoalProperties();
    }

    public void SetGoalProgress(IReadOnlyDictionary<string, int> progress)
    {
        _goalProgress.Clear();
        foreach (var goal in progress)
            _goalProgress[goal.Key] = goal.Value;
        RaiseGoalProperties();
    }

    public void ResetShiftResult()
    {
        IsShiftSuccess = false;
        IsScoreSubmitted = false;
        Score = 0;
        PlayerName = "Аноним";
        GameOverText = "";
    }

    private string GetGoalText(string typeId, string label)
    {
        if (!_goalTargets.TryGetValue(typeId, out int target))
            return "";
        _goalProgress.TryGetValue(typeId, out int progress);
        return $"{label}: {progress}/{target}";
    }

    private void RaiseGoalProperties()
    {
        this.RaisePropertyChanged(nameof(DirtGoalText));
        this.RaisePropertyChanged(nameof(ShelfGoalText));
        this.RaisePropertyChanged(nameof(CheckoutGoalText));
    }
}
