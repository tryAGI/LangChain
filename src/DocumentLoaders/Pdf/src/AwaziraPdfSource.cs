using Awazira.Pdf;
using Awazira.Pdf.Extract;

namespace LangChain.DocumentLoaders;

/// <summary>
/// Loads a PDF with Awazira.Pdf and returns one <see cref="Document"/> per page.
/// Text extraction is part of the free Awazira.Pdf Core and needs no licence file.
/// </summary>
/// <remarks>
/// Available on .NET 10 and later. The page number (starting at 1) is added
/// to the metadata as <c>page</c>, as <see cref="PdfPigPdfLoader"/> does.
/// </remarks>
public sealed class AwaziraPdfLoader : IDocumentLoader
{
    private readonly TextMode _mode;

    /// <summary>
    /// Creates a loader.
    /// </summary>
    /// <param name="mode">The order in which text is read from a page.</param>
    public AwaziraPdfLoader(TextMode mode = default)
    {
        _mode = mode;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyCollection<Document>> LoadAsync(
        DataSource dataSource,
        DocumentLoaderSettings? settings = null,
        CancellationToken cancellationToken = default)
    {
        dataSource = dataSource ?? throw new ArgumentNullException(paramName: nameof(dataSource));

        using var stream = await dataSource.GetStreamAsync(cancellationToken).ConfigureAwait(false);
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);

        using var file = PdfFile.Open(buffer.ToArray());
        var extractor = new PdfExtractor(file);

        var metadata = settings.CollectMetadataIfRequired(dataSource);

        var documents = new List<Document>();
        var number = 1;
        foreach (var page in extractor.GetPages())
        {
            cancellationToken.ThrowIfCancellationRequested();

            documents.Add(new Document(page.GetText(_mode), metadata?.With(new Dictionary<string, object>
            {
                { "page", number },
            })));
            number++;
        }

        return documents;
    }
}
