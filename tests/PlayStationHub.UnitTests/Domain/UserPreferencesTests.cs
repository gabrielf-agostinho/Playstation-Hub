using PlayStationHub.Domain.Common;
using PlayStationHub.Domain.Preferences;

namespace PlayStationHub.UnitTests.Domain;

public sealed class UserPreferencesTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void CreateDefault_uses_product_name_and_blue_accent()
    {
        var preferences = UserPreferences.CreateDefault(Now);

        Assert.Equal(UserPreferences.SingletonId, preferences.Id);
        Assert.Equal("PlayStation Hub", preferences.HubName);
        Assert.Equal(AccentColor.Blue, preferences.AccentColor);
        Assert.Equal(Now, preferences.UpdatedAt);
    }

    [Fact]
    public void Update_trims_name_and_records_time()
    {
        var preferences = UserPreferences.CreateDefault(Now);
        var later = Now.AddMinutes(5);

        preferences.Update("  Sala de jogos  ", AccentColor.Violet, reduceMotion: true, sidebarCollapsed: true, later);

        Assert.Equal("Sala de jogos", preferences.HubName);
        Assert.Equal(AccentColor.Violet, preferences.AccentColor);
        Assert.True(preferences.ReduceMotion);
        Assert.True(preferences.SidebarCollapsed);
        Assert.Equal(later, preferences.UpdatedAt);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Update_rejects_blank_name(string name)
    {
        var preferences = UserPreferences.CreateDefault(Now);

        var exception = Assert.Throws<DomainValidationException>(() =>
            preferences.Update(name, AccentColor.Blue, false, false, Now));

        Assert.Equal(nameof(UserPreferences.HubName), exception.Field);
    }

    [Fact]
    public void Update_rejects_name_longer_than_limit()
    {
        var preferences = UserPreferences.CreateDefault(Now);

        Assert.Throws<DomainValidationException>(() =>
            preferences.Update(new string('x', UserPreferences.HubNameMaxLength + 1), AccentColor.Blue, false, false, Now));
    }

    [Fact]
    public void Update_rejects_undefined_accent()
    {
        var preferences = UserPreferences.CreateDefault(Now);

        var exception = Assert.Throws<DomainValidationException>(() =>
            preferences.Update("Hub", (AccentColor)42, false, false, Now));

        Assert.Equal(nameof(UserPreferences.AccentColor), exception.Field);
    }
}
