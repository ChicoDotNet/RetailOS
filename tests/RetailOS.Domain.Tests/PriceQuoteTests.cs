using Microsoft.VisualStudio.TestTools.UnitTesting;
using RetailOS.Domain.Pricing;

namespace RetailOS.Domain.Tests;

[TestClass]
public sealed class PriceQuoteTests
{
    /// <summary>Verifies: Gross Margin And Markup Are Different And Round Up.</summary>
    [TestMethod]
    public void GrossMarginAndMarkupAreDifferentAndRoundUp()
    {
        var quote = PriceQuoteCalculator.Calculate(65m, 1m, PriceMethod.GrossMargin, .40m, .50m, .30m);
        Assert.AreEqual(108.50m, quote.NetPrice);
        Assert.IsFalse(quote.RequiresApproval);
        Assert.IsTrue(quote.ActualMargin >= .40m);
        var markup = PriceQuoteCalculator.Calculate(80m, 1m, PriceMethod.Markup, .50m, 1m, .40m);
        Assert.AreEqual(120m, markup.NetPrice);
        Assert.IsTrue(markup.RequiresApproval);
        Assert.AreEqual(1m/3m, markup.ActualMargin!.Value);
    }

    /// <summary>Verifies: Uses Stock To Sale Factor For Weighted And Package Prices.</summary>
    [TestMethod]
    public void UsesStockToSaleFactorForWeightedAndPackagePrices()
    {
        var gram = PriceQuoteCalculator.Calculate(180m, .001m, PriceMethod.Fixed, .26m, .01m, .25m);
        Assert.AreEqual(.18m, gram.CostPerSaleUnit);
        Assert.AreEqual(.26m, gram.NetPrice);
        var pack = PriceQuoteCalculator.Calculate(10m, 12m, PriceMethod.GrossMargin, .25m, .5m, .25m);
        Assert.AreEqual(120m, pack.CostPerSaleUnit);
        Assert.AreEqual(160m, pack.NetPrice);
        Assert.IsFalse(pack.RequiresApproval);
    }

    /// <summary>Verifies: Free Prices And Margin Floor Are Explicit.</summary>
    [TestMethod]
    public void FreePricesAndMarginFloorAreExplicit()
    {
        var free = PriceQuoteCalculator.Calculate(12m, 1m, PriceMethod.Fixed, 0m, .5m, 0m);
        Assert.IsNull(free.ActualMargin);
        Assert.IsTrue(free.RequiresApproval);
        var zeroCost = PriceQuoteCalculator.Calculate(0m, 1m, PriceMethod.Fixed, 10m, .5m, .9m);
        Assert.AreEqual(1m, zeroCost.ActualMargin!.Value);
        Assert.IsFalse(zeroCost.RequiresApproval);
        var exact = PriceQuoteCalculator.Calculate(60m, 1m, PriceMethod.Fixed, 100m, 1m, .4m);
        Assert.IsFalse(exact.RequiresApproval);
    }

    /// <summary>Verifies: Rejects Invalid Price Inputs.</summary>
    [TestMethod]
    public void RejectsInvalidPriceInputs()
    {
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => PriceQuoteCalculator.Calculate(-1m, 1m, PriceMethod.Fixed, 1m, .5m, 0m));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => PriceQuoteCalculator.Calculate(1m, 0m, PriceMethod.Fixed, 1m, .5m, 0m));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => PriceQuoteCalculator.Calculate(1m, 1m, PriceMethod.GrossMargin, 1m, .5m, 0m));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => PriceQuoteCalculator.Calculate(1m, 1m, PriceMethod.Markup, -1m, .5m, 0m));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => PriceQuoteCalculator.Calculate(1m, 1m, PriceMethod.Fixed, 1m, 0m, 0m));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => PriceQuoteCalculator.Calculate(1m, 1m, PriceMethod.Fixed, 1m, .5m, 1m));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => PriceQuoteCalculator.Calculate(1m, 1m, (PriceMethod)99, 1m, .5m, 0m));
    }

    private static readonly DateTimeOffset Now = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);
    private static PriceRule Rule(Guid list, Guid? branch, decimal minimum = 1m, int version = 1) =>
        new(Guid.NewGuid(), list, branch, version, minimum, Now.AddDays(-1), null, PriceMethod.Fixed, 100m, .5m, .3m);

    /// <summary>Verifies: Branch And Quantity Tier Have Deterministic Precedence.</summary>
    [TestMethod]
    public void BranchAndQuantityTierHaveDeterministicPrecedence()
    {
        var list = Guid.NewGuid();
        var branch = Guid.NewGuid();
        var global = Rule(list, null, 1m);
        var bulk = Rule(list, null, 12m);
        var local = Rule(list, branch, 1m);
        var localBulk = Rule(list, branch, 12m);
        var foreign = Rule(list, Guid.NewGuid(), 1m);
        var rules = new[] { bulk, global, foreign, localBulk, local };
        Assert.AreEqual(local, PriceRuleResolver.Resolve(rules, list, branch, 1m, Now).Rule);
        Assert.AreEqual(localBulk, PriceRuleResolver.Resolve(rules, list, branch, 12m, Now).Rule);
        Assert.AreEqual(bulk, PriceRuleResolver.Resolve(rules, list, Guid.NewGuid(), 12m, Now).Rule);
        Assert.AreEqual(PriceResolutionStatus.NotFound, PriceRuleResolver.Resolve(rules, Guid.NewGuid(), branch, 1m, Now).Status);
    }

    /// <summary>Verifies: Validity Is Half Open And Latest Version Wins Or Reports Ambiguity.</summary>
    [TestMethod]
    public void ValidityIsHalfOpenAndLatestVersionWinsOrReportsAmbiguity()
    {
        var list = Guid.NewGuid();
        var branch = Guid.NewGuid();
        var first = Rule(list, branch);
        var second = first with { Id = Guid.NewGuid(), Version = 2 };
        var expired = Rule(list, branch, 1m, 99) with { ValidUntil = Now };
        var future = Rule(list, branch, 1m, 100) with { ValidFrom = Now.AddHours(1) };
        Assert.AreEqual(second, PriceRuleResolver.Resolve([first, expired, future, second], list, branch, 1m, Now).Rule);
        var tie = second with { Id = Guid.NewGuid(), Value = 110m };
        Assert.AreEqual(PriceResolutionStatus.Ambiguous, PriceRuleResolver.Resolve([second, tie], list, branch, 1m, Now).Status);
        Assert.AreEqual(PriceResolutionStatus.NotFound, PriceRuleResolver.Resolve([expired, future], list, branch, 1m, Now).Status);
    }
    /// <summary>Verifies: Fixed Rounding And Zero Cost Zero Price Are Explicit.</summary>
    [TestMethod]
    public void FixedRoundingAndZeroCostZeroPriceAreExplicit()
    {
        var rounded = PriceQuoteCalculator.Calculate(2m, 1m, PriceMethod.Fixed, 10.01m, .5m, .3m);
        Assert.AreEqual(10.50m, rounded.NetPrice);
        var free = PriceQuoteCalculator.Calculate(0m, 1m, PriceMethod.Fixed, 0m, 1m, 0m);
        Assert.IsNull(free.ActualMargin);
        Assert.IsTrue(free.RequiresApproval);
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => PriceQuoteCalculator.Calculate(1m, 1m, PriceMethod.Fixed, -1m, 1m, 0m));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => PriceQuoteCalculator.Calculate(1m, 1m, PriceMethod.Fixed, 1m, 1m, -.01m));
    }

    /// <summary>Verifies: Rejects Malformed Applicable Rules And Invalid Request.</summary>
    [TestMethod]
    public void RejectsMalformedApplicableRulesAndInvalidRequest()
    {
        var list = Guid.NewGuid();
        var branch = Guid.NewGuid();
        var valid = Rule(list, branch);
        Assert.ThrowsException<ArgumentNullException>(() => PriceRuleResolver.Resolve(null!, list, branch, 1m, Now));
        Assert.ThrowsException<ArgumentException>(() => PriceRuleResolver.Resolve([valid], Guid.Empty, branch, 1m, Now));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => PriceRuleResolver.Resolve([valid], list, branch, 0m, Now));
        foreach (var invalid in new[] { valid with { Id = Guid.Empty }, valid with { Version = 0 }, valid with { MinimumQuantity = -1m }, valid with { ValidUntil = valid.ValidFrom } })
            Assert.ThrowsException<ArgumentException>(() => PriceRuleResolver.Resolve([invalid], list, branch, 1m, Now));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => PriceRuleResolver.Resolve([valid with { Increment = 0 }], list, branch, 1m, Now));
    }

    /// <summary>Verifies: More Recent Effective Date Precedes Version And Future Tier Is Not Eligible.</summary>
    [TestMethod]
    public void MoreRecentEffectiveDatePrecedesVersionAndFutureTierIsNotEligible()
    {
        var list = Guid.NewGuid();
        var branch = Guid.NewGuid();
        var older = Rule(list, branch, 1m, 99);
        var recent = Rule(list, branch, 1m, 1) with { ValidFrom = Now.AddHours(-1) };
        var futureTier = Rule(list, branch, 12m, 1);
        Assert.AreEqual(recent, PriceRuleResolver.Resolve([older, recent, futureTier], list, branch, 2m, Now).Rule);
        Assert.AreEqual(futureTier, PriceRuleResolver.Resolve([older, recent, futureTier], list, branch, 12m, Now).Rule);
    }
}
