using ReactiveUI;

namespace PTICA.ViewModels;

// Класс HudViewModel: данные подсказок и рейтинга HUD.
public sealed class HudViewModel : ReactiveObject
{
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
}
