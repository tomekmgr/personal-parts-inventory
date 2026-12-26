namespace Ppi.Domain.Tests;

public sealed class PriceSettingsTests
{
    [Fact]
    public void Prices_are_with_VAT_until_the_user_chooses()
    {
        var settings = PriceSettings.CreateDefault();

        Assert.True(settings.IncludeVat);
        Assert.Equal(1.23m, settings.Convert(1.23m, true, null));
        Assert.Equal(1.23m, settings.Convert(1m, false, 23));
        Assert.Null(settings.Convert(1m, false, null));
    }

    [Fact]
    public void The_prices_own_rate_goes_before_the_users()
    {
        var settings = PriceSettings.CreateDefault();
        settings.Update(false, 23);

        Assert.Equal(1m, settings.Convert(1.08m, true, 8));
        Assert.Equal(1m, settings.Convert(1.23m, true, null));
    }

    [Theory]
    [InlineData(false, null)]
    [InlineData(true, -1)]
    [InlineData(true, 101)]
    public void A_wrong_rate_changes_nothing(bool includeVat, int? vatRate)
    {
        var settings = PriceSettings.CreateDefault();

        Assert.True(settings.Update(includeVat, vatRate).IsError);
        Assert.Equal((true, null), (settings.IncludeVat, settings.VatRate));
    }
}
