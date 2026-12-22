using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Soenneker.Dtos.HttpClientOptions;
using Soenneker.Extensions.Configuration;
using Soenneker.TypesafeAi.HttpClients.Abstract;
using Soenneker.Utils.HttpClientCache.Abstract;

namespace Soenneker.TypesafeAi.HttpClients;

///<inheritdoc cref="ITypesafeAiOpenApiHttpClient"/>
public sealed class TypesafeAiOpenApiHttpClient : ITypesafeAiOpenApiHttpClient
{
    private string? _httpClientCacheKey;

    private readonly IHttpClientCache _httpClientCache;
    private readonly IConfiguration _config;

    private static readonly Uri _prodBaseAddress = new("https://api.typesafe.ai");

    public TypesafeAiOpenApiHttpClient(IHttpClientCache httpClientCache, IConfiguration config)
    {
        _httpClientCache = httpClientCache;
        _config = config;
    }

    public ValueTask<HttpClient> Get(CancellationToken cancellationToken = default)
    {
        return _httpClientCache.Get(Volatile.Read(ref _httpClientCacheKey) ?? InitializeCacheKey(), _config, static config =>
        {
            string? baseUrl = config["TypesafeAi:ClientBaseUrl"];
            var apiKey = config.GetStringStrict("TypesafeAi:ApiKey");
            string authHeaderName = config["TypesafeAi:AuthHeaderName"] ?? "Authorization";
            string? template = config["TypesafeAi:AuthHeaderValueTemplate"];
            string authHeaderValue = template is null ? "Bearer " + apiKey : template.Replace("{token}", apiKey, StringComparison.Ordinal);

            return new HttpClientOptions
            {
                BaseAddress = baseUrl is null ? _prodBaseAddress : new Uri(baseUrl),
                DefaultRequestHeaders = new Dictionary<string, string>
                {
                    {authHeaderName, authHeaderValue},
                }
            };
        }, cancellationToken);
    }

    private string InitializeCacheKey()
    {
        Span<byte> bytes = stackalloc byte[16];
        Guid.NewGuid().TryWriteBytes(bytes);
        string key = System.Buffers.Text.Base64Url.EncodeToString(bytes);
        return Interlocked.CompareExchange(ref _httpClientCacheKey, key, null) ?? key;
    }

    public void Dispose()
    {
        if (Volatile.Read(ref _httpClientCacheKey) is { } key)
            _httpClientCache.RemoveSync(key);
    }

    public ValueTask DisposeAsync()
    {
        return Volatile.Read(ref _httpClientCacheKey) is { } key ? _httpClientCache.Remove(key) : default;
    }
}
