using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Poker.Domain.Financial;

namespace Poker.Api.IntegrationTests;

public sealed class SettlementMoneyTests
{
    [Fact]
    public void T14UsesNegativeFloorAndOriginalJoinOrderForTies()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var third = Guid.NewGuid();
        var result = SettlementMoney.Allocate(
        [
            new(third, 3, 2, 0),
            new(second, 2, 1, 0),
            new(first, 1, -3, 0),
        ], 0.01m, 2, 2);

        Assert.Equal(1, result.Single(item => item.ParticipantId == third).MinorUnits);
        Assert.Equal(0, result.Single(item => item.ParticipantId == second).MinorUnits);
        var earliest = result.Single(item => item.ParticipantId == first);
        Assert.Equal(-1, earliest.MinorUnits);
        Assert.True(earliest.ReceivedRemainder);
        Assert.Single(result, item => item.ReceivedRemainder);
        Assert.Equal(0, result.Sum(item => item.MinorUnits));
    }

    [Fact]
    public void RepeatingRatiosRemainExactUntilRemainderAllocation()
    {
        var ids = Enumerable.Range(0, 4).Select(_ => Guid.NewGuid()).ToArray();
        var result = SettlementMoney.Allocate(
        [
            new(ids[0], 1, -300, 0),
            new(ids[1], 2, 100, 0),
            new(ids[2], 3, 100, 0),
            new(ids[3], 4, 100, 0),
        ], 10m, 2, 300);

        Assert.Equal(new long[] { -1000, 334, 333, 333 }, result.Select(item => item.MinorUnits));
        Assert.Equal(ids[1], Assert.Single(result, item => item.ReceivedRemainder).ParticipantId);
        Assert.Equal(0, result.Sum(item => item.MinorUnits));
    }

    [Theory]
    [InlineData("USD", 10, -1000, 334, 333, 333)]
    [InlineData("INR", 100, -10000, 3334, 3333, 3333)]
    public void KnownCurrencyTotalsMatchIndependentExpectedMinorUnits(
        string currency, int buyInAmount, long debtor, long firstWinner, long secondWinner, long thirdWinner)
    {
        var result = SettlementMoney.Allocate(
        [
            new(Guid.NewGuid(), 1, -300, 0),
            new(Guid.NewGuid(), 2, 100, 0),
            new(Guid.NewGuid(), 3, 100, 0),
            new(Guid.NewGuid(), 4, 100, 0),
        ], buyInAmount, 2, 300);

        var expected = new[] { debtor, firstWinner, secondWinner, thirdWinner };
        var actual = result.Select(item => item.MinorUnits).ToArray();
        Assert.True(expected.SequenceEqual(actual),
            $"{currency}: expected [{string.Join(", ", expected)}], got [{string.Join(", ", actual)}].");
        Assert.Equal(0, result.Sum(item => item.MinorUnits));
        Assert.True(result[1].ReceivedRemainder);
    }

    [Fact]
    public void LargestRemainderBeatsEarlierJoinOrderAndExpensesStayExact()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var third = Guid.NewGuid();
        var result = SettlementMoney.Allocate(
        [
            new(first, 1, -5, -10),
            new(second, 2, 1, 7),
            new(third, 3, 4, 3),
        ], 0.01m, 2, 6);

        Assert.Equal(new long[] { -11, 7, 4 }, result.Select(item => item.MinorUnits));
        Assert.Equal(third, Assert.Single(result, item => item.ReceivedRemainder).ParticipantId);
    }

    [Theory]
    [InlineData(0, "25", 25)]
    [InlineData(2, "12.34", 1234)]
    [InlineData(3, "-1.234", -1234)]
    public void ConversionUsesCurrencyScaleExactly(int scale, string text, long expected)
    {
        var amount = decimal.Parse(text, System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal(expected, SettlementMoney.ToMinorUnits(amount, scale));
    }

    [Theory]
    [InlineData(0, "1")]
    [InlineData(2, "0.01")]
    [InlineData(3, "0.001")]
    public void AllocationUsesTheConfiguredMinorUnitScale(int scale, string text)
    {
        var amount = decimal.Parse(text, System.Globalization.CultureInfo.InvariantCulture);
        var result = SettlementMoney.Allocate(
        [
            new(Guid.NewGuid(), 1, -3, 0),
            new(Guid.NewGuid(), 2, 1, 0),
            new(Guid.NewGuid(), 3, 2, 0),
        ], amount, scale, 2);

        Assert.Equal(new long[] { -1, 0, 1 }, result.Select(item => item.MinorUnits));
    }

    [Fact]
    public void ConversionRejectsFractionalMinorUnitsAndStorageOverflow()
    {
        Assert.Throws<ArgumentException>(() => SettlementMoney.ToMinorUnits(1.001m, 2));
        Assert.Throws<OverflowException>(() => SettlementMoney.ToMinorUnits(100_000_000_000_000m, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => SettlementMoney.ToMinorUnits(1m, 4));
    }

    [Fact]
    public void UnreconciledPointsCannotBeHiddenByMonetaryRounding()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        Assert.Throws<InvalidOperationException>(() => SettlementMoney.Allocate(
        [
            new(first, 1, -1, 1),
            new(second, 2, 0, -1),
        ], 0.01m, 2, 200));
        Assert.Throws<InvalidOperationException>(() => SettlementMoney.Allocate(
        [
            new(first, 1, -1, 0),
            new(second, 2, 1, 1),
        ], 0.01m, 2, 200));
    }

    [Fact]
    public void RejectsDuplicateParticipantsAndInvalidGameRatio()
    {
        var id = Guid.NewGuid();
        var input = new SettlementBalanceInput[]
        {
            new(id, 1, 0, 0),
            new(id, 2, 0, 0),
        };
        Assert.Throws<ArgumentException>(() => SettlementMoney.Allocate(input, 1m, 2, 200));
        Assert.Throws<ArgumentOutOfRangeException>(() => SettlementMoney.Allocate([], 1m, 2, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => SettlementMoney.Allocate([], 100_001m, 2, 200));
    }

    [Fact]
    public void OverflowIsRejectedRatherThanReturningPartialBalances()
    {
        Assert.Throws<OverflowException>(() => SettlementMoney.Allocate(
        [
            new(Guid.NewGuid(), 1, -100_000_000_000, 0),
            new(Guid.NewGuid(), 2, 100_000_000_000, 0),
        ], 100_000m, 2, 2));
    }

    [Fact]
    public void RangeIsCheckedAfterTheFinalRemainderIsAwarded()
    {
        var result = SettlementMoney.Allocate(
        [
            new(Guid.NewGuid(), 1, -1, -9_999_999_999_999_999),
            new(Guid.NewGuid(), 2, 1, 9_999_999_999_999_999),
        ], 0.01m, 2, 2);

        Assert.Equal(-9_999_999_999_999_999, result[0].MinorUnits);
        Assert.Equal(9_999_999_999_999_999, result[1].MinorUnits);
        Assert.True(result[0].ReceivedRemainder);
    }

    [Theory]
    [InlineData("USD", -9_999_999_999_999_999)]
    [InlineData("USD", 9_999_999_999_999_999)]
    [InlineData("INR", -9_999_999_999_999_999)]
    [InlineData("INR", 9_999_999_999_999_999)]
    public async Task SyntheticDtoRoundTripsExactMinorUnitsThroughJavaScript(string currency, long boundary)
    {
        var result = SettlementMoney.Allocate(
        [
            new(Guid.NewGuid(), 1, 0, boundary),
            new(Guid.NewGuid(), 2, 0, -boundary),
        ], 10m, 2, 200);
        var dto = SyntheticMoneyDto.FromMinorUnits(currency, result[0].MinorUnits);
        var json = JsonSerializer.Serialize(dto);
        using (var document = JsonDocument.Parse(json))
        {
            Assert.Equal(JsonValueKind.String, document.RootElement.GetProperty("MinorUnits").ValueKind);
        }

        var javascriptJson = await RoundTripThroughNodeAsync(json);
        var roundTrip = JsonSerializer.Deserialize<SyntheticMoneyDto>(javascriptJson);
        Assert.Equal(dto, roundTrip);
        Assert.Equal(boundary, long.Parse(roundTrip!.MinorUnits, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture));
    }

    private static async Task<string> RoundTripThroughNodeAsync(string json)
    {
        const string script = """
            const fs = require('node:fs');
            const value = JSON.parse(fs.readFileSync(0, 'utf8'));
            if (typeof value.MinorUnits !== 'string' ||
                !/^-?(0|[1-9]\d*)$/.test(value.MinorUnits) ||
                BigInt(value.MinorUnits).toString() !== value.MinorUnits) {
                throw new Error('MinorUnits must be a canonical integer string');
            }
            process.stdout.write(JSON.stringify(value));
            """;
        var startInfo = new ProcessStartInfo
        {
            FileName = "node",
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        startInfo.ArgumentList.Add("-e");
        startInfo.ArgumentList.Add(script);
        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Failed to start Node.js for the JSON round trip.");
        await process.StandardInput.WriteAsync(json);
        process.StandardInput.Close();
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested)
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException("Node.js did not complete the JSON round trip.");
        }

        Assert.True(process.ExitCode == 0, $"Node.js JSON round trip failed: {await error}");
        return await output;
    }
}
