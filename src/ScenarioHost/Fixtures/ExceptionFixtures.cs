namespace ScenarioHost.Fixtures;

/// <summary>A deliberately obscure failure used to build multi-level InnerException chains for !wpe/!wdae.</summary>
public sealed class DownstreamServiceException : Exception
{
    public DownstreamServiceException(string message, Exception? inner = null) : base(message, inner)
    {
    }
}

/// <summary>Catches and roots a variety of exception types/stacks so !wdae has a non-trivial heap to enumerate.</summary>
public sealed class ExceptionFixtures
{
    private readonly List<Exception> _caught = new();

    public IReadOnlyList<Exception> Caught => _caught;

    public ExceptionFixtures()
    {
        Capture(() => throw new ArgumentException("Value must be a positive integer", "count"));
        Capture(() => throw new InvalidOperationException("Could not retrieve a valid identity for the request"));
        Capture(() => throw new UriFormatException("Invalid URI: The format of the URI could not be determined"));
        Capture(() => throw new UnauthorizedAccessException("Attempted to perform an unauthorized operation"));
        Capture(() => throw new KeyNotFoundException("The given key 'missing-order' was not present in the dictionary"));
        Capture(() => ThrowWithInnerChain());

        // A couple of instances of the same type/stack to mimic the docs' "duplicate types in similar stacks" note.
        Capture(() => throw new ArgumentException("Value must be a positive integer", "page"));
        Capture(() => throw new ArgumentException("Value must be a positive integer", "pageSize"));
    }

    public void RecordFromRequest(Exception exception) => Capture(exception);

    private void Capture(Action throwing)
    {
        try
        {
            throwing();
        }
        catch (Exception ex)
        {
            Capture(ex);
        }
    }

    private void Capture(Exception exception)
    {
        lock (_caught)
        {
            _caught.Add(exception);
        }
    }

    private static void ThrowWithInnerChain()
    {
        try
        {
            try
            {
                throw new TimeoutException("The downstream endpoint did not respond within 00:00:30");
            }
            catch (Exception inner)
            {
                throw new DownstreamServiceException("Could not complete order lookup", inner);
            }
        }
        catch (Exception outer)
        {
            throw new InvalidOperationException("Order pipeline failed", outer);
        }
    }
}
