namespace MOSTComputers.UI.Web.Client2.Endpoints;

internal sealed class CustomJsonProblemDetailsWriter(
    [FromKeyedServices(CustomJsonProblemDetailsWriter.DefaultProblemDetailsWriterKey)] IProblemDetailsWriter defaultProblemDetailsWriter)
    : IProblemDetailsWriter
{
    internal const string DefaultProblemDetailsWriterKey = "DefaultProblemDetailsWriter";

    private readonly IProblemDetailsWriter _defaultProblemDetailsWriter = defaultProblemDetailsWriter;

    public bool CanWrite(ProblemDetailsContext context)
    {
        return true;
    }
 
    public ValueTask WriteAsync(ProblemDetailsContext context)
    {
        return _defaultProblemDetailsWriter.WriteAsync(context);
    }
}
