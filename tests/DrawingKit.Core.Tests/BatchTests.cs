using DrawingKit.Core;

namespace DrawingKit.Core.Tests;

public sealed class BatchTests
{
    private sealed class FakeTransaction : ITransaction
    {
        public int Commits { get; private set; }

        public int Aborts { get; private set; }

        public void Commit() => Commits++;

        public void Abort() => Aborts++;
    }

    [Fact]
    public void EverySuccessfulDocumentIsCommittedOnce()
    {
        var transactions = new List<FakeTransaction>();

        var results = Batch.Run(
            new[] { "a", "b" },
            document => document,
            _ =>
            {
                var transaction = new FakeTransaction();
                transactions.Add(transaction);
                return transaction;
            },
            _ => { });

        Assert.Equal(new[] { "a", "b" }, results.Select(result => result.Document));
        Assert.All(results, result => Assert.Null(result.Error));
        Assert.All(transactions, transaction =>
        {
            Assert.Equal(1, transaction.Commits);
            Assert.Equal(0, transaction.Aborts);
        });
    }

    [Fact]
    public void AFailureAbortsThatDocumentAndTheBatchContinues()
    {
        var transactions = new Dictionary<string, FakeTransaction>();

        var results = Batch.Run(
            new[] { "first", "broken", "last" },
            document => document,
            document =>
            {
                var transaction = new FakeTransaction();
                transactions[document] = transaction;
                return transaction;
            },
            document =>
            {
                if (document == "broken")
                {
                    throw new InvalidOperationException("the model could not be read");
                }
            });

        Assert.Null(results[0].Error);
        Assert.Equal("the model could not be read", results[1].Error);
        Assert.Null(results[2].Error);
        Assert.Equal(1, transactions["first"].Commits);
        Assert.Equal(1, transactions["broken"].Aborts);
        Assert.Equal(0, transactions["broken"].Commits);
        Assert.Equal(1, transactions["last"].Commits);
    }

    [Fact]
    public void ADocumentWhoseNameCannotBeReadIsReportedAndTheBatchContinues()
    {
        var transactions = new List<FakeTransaction>();

        var results = Batch.Run(
            new[] { "nameless", "second" },
            document => document == "nameless" ? throw new InvalidOperationException("DisplayName failed") : document,
            _ =>
            {
                var transaction = new FakeTransaction();
                transactions.Add(transaction);
                return transaction;
            },
            _ => { });

        Assert.Equal("?", results[0].Document);
        Assert.Equal("DisplayName failed", results[0].Error);
        Assert.Null(results[1].Error);
        Assert.Equal(1, transactions[0].Commits);
    }

    [Fact]
    public void ATransactionThatCannotStartIsReportedAndSkipped()
    {
        var transactions = new List<FakeTransaction>();

        var results = Batch.Run(
            new[] { "wedged" },
            document => document,
            _ => throw new InvalidOperationException("no transaction manager"),
            _ => throw new InvalidOperationException("the work must not run"));

        Assert.Equal("no transaction manager", Assert.Single(results).Error);
        Assert.Empty(transactions);
    }
}
