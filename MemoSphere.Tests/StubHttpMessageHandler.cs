namespace MemoSphere.WPF.Tests
{
    /// <summary>A kérésből a teszteléshez szükséges adatok (a kérés objektumot a GeminiService megszünteti).</summary>
    internal sealed record RecordedRequest(Uri? Uri, string? ApiKey, string? Body);

    /// <summary>
    /// Hálózat nélküli HttpMessageHandler: sorban adja vissza az előre megadott válaszokat,
    /// az utolsó válasz ismétlődik, ha több kérés érkezik, mint ahány válasz van megadva.
    /// </summary>
    internal sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Queue<Func<HttpResponseMessage>> _responses;

        public List<RecordedRequest> Requests { get; } = new();

        public StubHttpMessageHandler(params Func<HttpResponseMessage>[] responses)
        {
            if (responses.Length == 0)
                throw new ArgumentException("Legalább egy választ meg kell adni.", nameof(responses));

            _responses = new Queue<Func<HttpResponseMessage>>(responses);
        }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string? apiKey = request.Headers.TryGetValues("x-goog-api-key", out var values)
                ? values.FirstOrDefault()
                : null;

            string? body = request.Content == null
                ? null
                : await request.Content.ReadAsStringAsync(cancellationToken);

            Requests.Add(new RecordedRequest(request.RequestUri, apiKey, body));

            var next = _responses.Count > 1 ? _responses.Dequeue() : _responses.Peek();
            return next();
        }
    }
}