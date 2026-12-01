using System.Text;
using System.Text.RegularExpressions;
using PlayStationHub.Domain.Common;

namespace PlayStationHub.Domain.Games;

public enum GamePlatform
{
    Ps5 = 0,
    Ps4 = 1,
    Ps3 = 2,
    PsVita = 3,
    Pc = 4,
    Other = 5,
}

/// <summary>Where a library entry came from; PSN entries are kept in sync, manual ones only change when edited.</summary>
public enum GameSource
{
    Manual = 0,
    Psn = 1,
}

public sealed partial class Game
{
    public const int TitleMaxLength = 120;
    public const int CategoryMaxLength = 40;
    public const int TitleIdLength = 12;

    private Game()
    {
        Title = string.Empty;
        SearchName = string.Empty;
    }

    public Guid Id { get; private set; }

    public string Title { get; private set; }

    /// <summary>Lowercase title without accents, used for searching ("pokemon" finds "Pokémon").</summary>
    public string SearchName { get; private set; }

    /// <summary>PlayStation title id (e.g. PPSA01234_00, CUSA01234_00); optional for manual entries.</summary>
    public string? TitleId { get; private set; }

    public GamePlatform Platform { get; private set; }

    /// <summary>Free label chosen by the user (genre, collection…).</summary>
    public string? Category { get; private set; }

    public string? CoverImageId { get; private set; }

    public GameSource Source { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static Game AddManual(string title, string? titleId, GamePlatform platform, string? category, DateTimeOffset now)
    {
        var game = new Game { Id = Guid.CreateVersion7(now), Source = GameSource.Manual, CreatedAt = now };
        game.Edit(title, titleId, platform, category, now);
        return game;
    }

    public void Edit(string title, string? titleId, GamePlatform platform, string? category, DateTimeOffset now)
    {
        Title = NormalizeTitle(title);
        SearchName = Searchable(Title);
        TitleId = NormalizeTitleId(titleId);
        Platform = Enum.IsDefined(platform) ? platform : throw new DomainValidationException(nameof(Platform), "Plataforma inválida.");
        Category = NormalizeCategory(category);
        UpdatedAt = now;
    }

    public void SetCover(string? imageId, DateTimeOffset now)
    {
        CoverImageId = imageId;
        UpdatedAt = now;
    }

    /// <summary>
    /// Lowercase, accent-free form of a text, for matching user searches. Uses an explicit table instead of Unicode
    /// normalization, which is unavailable with invariant globalization (how the hub runs).
    /// </summary>
    public static string Searchable(string text)
    {
        var lower = (text ?? string.Empty).Trim().ToLowerInvariant();
        var builder = new StringBuilder(lower.Length);
        foreach (var character in lower)
        {
            if (Folding.TryGetValue(character, out var replacement))
            {
                builder.Append(replacement);
            }
            else
            {
                builder.Append(character);
            }
        }

        return builder.ToString();
    }

    private static readonly Dictionary<char, string> Folding = BuildFolding();

    private static Dictionary<char, string> BuildFolding()
    {
        var table = new Dictionary<char, string>();
        foreach (var (accented, plain) in new[]
        {
            ("àáâãäåāăą", "a"), ("çćĉċč", "c"), ("ďđ", "d"), ("èéêëēĕėęě", "e"), ("ĝğġģ", "g"), ("ĥħ", "h"),
            ("ìíîïĩīĭįı", "i"), ("ĵ", "j"), ("ķ", "k"), ("ĺļľŀł", "l"), ("ñńņňŉ", "n"), ("òóôõöøōŏő", "o"),
            ("ŕŗř", "r"), ("śŝşš", "s"), ("ţťŧ", "t"), ("ùúûüũūŭůűų", "u"), ("ŵ", "w"), ("ýÿŷ", "y"), ("źżž", "z"),
        })
        {
            foreach (var character in accented)
            {
                table[character] = plain;
            }
        }

        table['æ'] = "ae";
        table['œ'] = "oe";
        table['ß'] = "ss";
        return table;
    }

    private static string NormalizeTitle(string title)
    {
        var trimmed = title?.Trim() ?? string.Empty;
        return trimmed.Length switch
        {
            0 => throw new DomainValidationException(nameof(Title), "O nome do jogo é obrigatório."),
            > TitleMaxLength => throw new DomainValidationException(nameof(Title), $"O nome do jogo deve ter no máximo {TitleMaxLength} caracteres."),
            _ => trimmed,
        };
    }

    private static string? NormalizeTitleId(string? titleId)
    {
        var trimmed = titleId?.Trim().ToUpperInvariant() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            return null;
        }

        if (!TitleIdPattern().IsMatch(trimmed))
        {
            throw new DomainValidationException(nameof(TitleId), "Use o formato da PlayStation Store, como PPSA01234_00 ou CUSA01234_00.");
        }

        return trimmed.Contains('_', StringComparison.Ordinal) ? trimmed : trimmed + "_00";
    }

    private static string? NormalizeCategory(string? category)
    {
        var trimmed = category?.Trim() ?? string.Empty;
        if (trimmed.Length > CategoryMaxLength)
        {
            throw new DomainValidationException(nameof(Category), $"A categoria deve ter no máximo {CategoryMaxLength} caracteres.");
        }

        return trimmed.Length == 0 ? null : trimmed;
    }

    [GeneratedRegex("^[A-Z]{4}[0-9]{5}(_[0-9]{2})?$")]
    private static partial Regex TitleIdPattern();
}
