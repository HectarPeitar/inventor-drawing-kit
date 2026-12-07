namespace DrawingKit.Core;

/// <summary>
/// The part of an Inventor transaction the batch needs. Inventor's transaction object must not
/// be touched after Commit/Abort — its State throws E_FAIL — so the batch never does.
/// </summary>
public interface ITransaction
{
    void Commit();

    void Abort();
}

/// <summary>One document's outcome; <see cref="Error"/> is null when the document was committed.</summary>
public sealed record DocumentResult(string Document, string? Error);

/// <summary>
/// One transaction per document. A document that fails is aborted, its message is recorded and
/// the batch continues; nothing is retried and no transaction is left open.
/// </summary>
public static class Batch
{
    public static IReadOnlyList<DocumentResult> Run<TDocument>(
        IEnumerable<TDocument> documents,
        Func<TDocument, string> nameOf,
        Func<TDocument, ITransaction> beginTransaction,
        Action<TDocument> work)
    {
        var results = new List<DocumentResult>();
        foreach (var document in documents)
        {
            // Reading a document's name is itself a document read (DisplayName can throw on a model
            // that will not open), so it belongs inside the per-document try.
            var name = "?";
            ITransaction? transaction = null;
            try
            {
                name = nameOf(document);
                transaction = beginTransaction(document);
                work(document);
                transaction.Commit();
                results.Add(new DocumentResult(name, null));
            }
            catch (Exception ex)
            {
                try
                {
                    transaction?.Abort();
                }
                catch
                {
                    // The first failure is the one to report; a failed Abort must not replace it.
                }

                results.Add(new DocumentResult(name, ex.Message));
            }
        }

        return results;
    }
}
