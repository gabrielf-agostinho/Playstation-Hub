using PlayStationHub.Domain.Common;
using PlayStationHub.Domain.Games;
using PlayStationHub.Infrastructure.Images;

namespace PlayStationHub.UnitTests.Domain;

public sealed class GameTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Manual_game_is_normalized()
    {
        var game = Game.AddManual("  Pokémon Legends  ", "ppsa01234", GamePlatform.Ps5, "  RPG ", Now);

        Assert.Equal("Pokémon Legends", game.Title);
        Assert.Equal("pokemon legends", game.SearchName);
        Assert.Equal("PPSA01234_00", game.TitleId);
        Assert.Equal("RPG", game.Category);
        Assert.Equal(GameSource.Manual, game.Source);
    }

    [Theory]
    [InlineData("", null, nameof(Game.Title))]
    [InlineData("Jogo", "PPSA1234", nameof(Game.TitleId))]
    [InlineData("Jogo", "12345678901", nameof(Game.TitleId))]
    public void Invalid_values_are_rejected(string title, string? titleId, string field)
    {
        var error = Assert.Throws<DomainValidationException>(() => Game.AddManual(title, titleId, GamePlatform.Ps4, null, Now));
        Assert.Equal(field, error.Field);
    }

    [Theory]
    [InlineData("ÁÉÍÓÚ Çã", "aeiou ca")]
    [InlineData("  Ratchet & Clank ", "ratchet & clank")]
    public void Search_text_ignores_case_and_accents(string input, string expected) =>
        Assert.Equal(expected, Game.Searchable(input));

    [Theory]
    [InlineData(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D }, "png")]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 }, "jpg")]
    [InlineData(new byte[] { 0x52, 0x49, 0x46, 0x46, 0, 0, 0, 0, 0x57, 0x45, 0x42, 0x50 }, "webp")]
    [InlineData(new byte[] { 0x3C, 0x73, 0x76, 0x67 }, null)]
    public void Uploaded_images_are_identified_by_their_bytes(byte[] header, string? expected) =>
        Assert.Equal(expected, FileImageCache.Sniff(header));
}
