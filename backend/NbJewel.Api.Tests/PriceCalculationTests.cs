// Role: Tests price calculation. The Golden Crest Jewellers data has realistic rates (24K 7800,
// 22K 7150, 18K 5850 INR per gram), so a 22K item prices above a lighter 18K item. A
// separate test uses the test-only poisoned fixture (22K rate 1.00) to confirm the math
// follows whatever rate the data holds, which the chatbot grounding tests rely on.

using NbJewel.Api.Models;

namespace NbJewel.Api.Tests;

public sealed class PriceCalculationTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    [Theory]
    [MemberData(nameof(Repos.Providers), MemberType = typeof(Repos))]
    public async Task RubyPendantNecklace_UsesLatest22KRateAndPercentMakingCharge(string provider)
    {
        var price = await Repos.Create(provider).GetPriceAsync(1, Ct); // 42.5 g of 22K, 12% making, 3% VAT

        Assert.NotNull(price);
        Assert.Equal(7150m, price.RatePerGram);
        Assert.Equal(42.5m, price.NetWeight);
        Assert.Equal(303875.00m, price.MetalValue);
        Assert.Equal(36465.00m, price.MakingCharge);
        Assert.Equal(10210.20m, price.VatAmount);
        Assert.Equal(350550.20m, price.TotalPrice);
    }

    [Theory]
    [MemberData(nameof(Repos.Providers), MemberType = typeof(Repos))]
    public async Task SerpentBangle_18K_UsesThe18KRate(string provider)
    {
        var price = await Repos.Create(provider).GetPriceAsync(37, Ct); // 26 g of 18K, 12% making, 3% VAT

        Assert.NotNull(price);
        Assert.Equal(5850m, price.RatePerGram);
        Assert.Equal(152100.00m, price.MetalValue);
        Assert.Equal(18252.00m, price.MakingCharge);
        Assert.Equal(175462.56m, price.TotalPrice); // Sum of the displayed rounded components.
    }

    [Theory]
    [MemberData(nameof(Repos.Providers), MemberType = typeof(Repos))]
    public async Task DemoRates_AreOrdered24KAbove22KAbove18K(string provider)
    {
        var rates = await Repos.Create(provider).GetLatestRatesAsync(Ct);
        decimal Rate(string purity) => rates.Single(r => r.MetalType == "Gold" && r.Purity == purity).RatePerGram;

        Assert.True(Rate("24K") > Rate("22K"));
        Assert.True(Rate("22K") > Rate("18K"));
    }

    [Theory]
    [MemberData(nameof(Repos.Providers), MemberType = typeof(Repos))]
    public async Task A22KItemIsNotPricedBelowALighter18KItemWithTheSameMakingType(string provider)
    {
        // Both items use a percent making charge. The 22K necklace is heavier, but even per gram
        // of metal the 22K rate must be higher, so 22K of equal weight costs more.
        var repository = Repos.Create(provider);
        var item22 = (await repository.GetItemAsync(1, Ct))!;
        var item18 = (await repository.GetItemAsync(37, Ct))!;
        Assert.Equal("22K", item22.Purity);
        Assert.Equal("18K", item18.Purity);
        Assert.True(item22.NetWt > item18.NetWt);

        var price22 = (await repository.GetPriceAsync(1, Ct))!;
        var price18 = (await repository.GetPriceAsync(37, Ct))!;
        Assert.True(price22.TotalPrice > price18.TotalPrice);
        Assert.True(price22.RatePerGram > price18.RatePerGram);
    }

    [Theory]
    [MemberData(nameof(Repos.Providers), MemberType = typeof(Repos))]
    public async Task PoisonedFixture_PricesFromThePoisonedRate_NotFromTheDemoData(string provider)
    {
        var price = await Repos.CreateWithRates(provider, "metal-rates.poisoned.json").GetPriceAsync(1, Ct);

        Assert.NotNull(price);
        Assert.Equal(1m, price.RatePerGram);
        Assert.Equal(5.10m, price.MakingCharge);  // 42.5 g at 1.00, 12% making
        Assert.Equal(49.03m, price.TotalPrice);   // 42.50 + 5.10 + 3% VAT 1.43
    }
}
