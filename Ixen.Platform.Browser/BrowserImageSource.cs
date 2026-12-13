using Ixen.Core;
using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Ixen.Platform.Browser
{
    internal sealed class BrowserImageSource : IAsyncImageSource
    {
        private readonly HttpClient _client;

        internal BrowserImageSource(Uri baseAddress)
        {
            _client = new HttpClient { BaseAddress = baseAddress };
        }

        public Stream Open(string name) => null;

        public async Task<Stream> OpenAsync(string name, CancellationToken cancellation)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return null;
            }

            try
            {
                using (HttpResponseMessage response = await _client.GetAsync(name.Replace('\\', '/'), cancellation))
                {
                    if (!response.IsSuccessStatusCode)
                    {
                        return null;
                    }

                    byte[] bytes = await response.Content.ReadAsByteArrayAsync(cancellation);

                    return new MemoryStream(bytes);
                }
            }
            catch (HttpRequestException)
            {
                return null;
            }
        }
    }
}
