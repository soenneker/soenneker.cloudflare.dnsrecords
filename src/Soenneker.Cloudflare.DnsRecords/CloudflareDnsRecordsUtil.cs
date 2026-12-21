using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Kiota.Abstractions;
using Soenneker.Cloudflare.DnsRecords.Abstract;
using Soenneker.Cloudflare.OpenApiClient.Models;
using Soenneker.Cloudflare.OpenApiClient.Zones.Item.Dns_records;
using Soenneker.Cloudflare.OpenApiClient.Zones.Item.Dns_records.Item;
using Soenneker.Cloudflare.Utils.Client.Abstract;
using Soenneker.Extensions.Task;
using Soenneker.Extensions.ValueTask;

namespace Soenneker.Cloudflare.DnsRecords;

/// <inheritdoc cref="ICloudflareDnsRecordsUtil" />
public sealed class CloudflareDnsRecordsUtil : ICloudflareDnsRecordsUtil
{
    private static readonly Action<ILogger, string?, string?, string?, Exception?> _logAddARecord =
        LoggerMessage.Define<string?, string?, string?>(LogLevel.Information, default, "Adding A record for zone {ZoneId}: {Name} -> {Content}");

    private static readonly Action<ILogger, string?, string?, string?, Exception?> _logAddCnameRecord =
        LoggerMessage.Define<string?, string?, string?>(LogLevel.Information, default, "Adding CNAME record for zone {ZoneId}: {Name} -> {Content}");

    private static readonly Action<ILogger, string?, string?, string?, Exception?> _logAddTxtRecord =
        LoggerMessage.Define<string?, string?, string?>(LogLevel.Information, default, "Adding TXT record for zone {ZoneId}: {Name} -> {Content}");

    private static readonly Action<ILogger, string?, string?, string?, int, Exception?> _logAddMxRecord =
        LoggerMessage.Define<string?, string?, string?, int>(LogLevel.Information, default, "Adding MX record for zone {ZoneId}: {Name} -> {Content} (Priority: {Priority})");

    private static readonly Action<ILogger, string?, string?, string?, Exception?> _logAddRecordSucceeded =
        LoggerMessage.Define<string?, string?, string?>(LogLevel.Information, default, "Successfully added {Type} record for zone {ZoneId}: {Name}");

    private static readonly Action<ILogger, string?, string?, string?, Exception?> _logAddRecordFailed =
        LoggerMessage.Define<string?, string?, string?>(LogLevel.Error, default, "Failed to add {Type} record for zone {ZoneId}: {Name}");

    private static readonly Action<ILogger, string?, string?, Exception?> _logDeleteRecordById =
        LoggerMessage.Define<string?, string?>(LogLevel.Information, default, "Deleting DNS record {RecordId} from zone {ZoneId}");

    private static readonly Action<ILogger, string?, string?, Exception?> _logDeleteRecordByIdSucceeded =
        LoggerMessage.Define<string?, string?>(LogLevel.Information, default, "Successfully deleted DNS record {RecordId} from zone {ZoneId}");

    private static readonly Action<ILogger, string?, string?, Exception?> _logDeleteRecordByIdFailed =
        LoggerMessage.Define<string?, string?>(LogLevel.Error, default, "Failed to delete DNS record {RecordId} from zone {ZoneId}");

    private static readonly Action<ILogger, string?, string?, string?, Exception?> _logDeleteRecordByNameAndType =
        LoggerMessage.Define<string?, string?, string?>(LogLevel.Information, default, "Deleting {Type} record {Name} from zone {ZoneId}");

    private static readonly Action<ILogger, string?, Exception?> _logDeleteRecordByNameAndTypeWarning =
        LoggerMessage.Define<string?>(LogLevel.Warning, default, "No DNS records found in zone {ZoneId}");

    private static readonly Action<ILogger, string?, string?, string?, Exception?> _logRecordNotFound =
        LoggerMessage.Define<string?, string?, string?>(LogLevel.Warning, default, "No {Type} record found with name {Name} in zone {ZoneId}");

    private static readonly Action<ILogger, string?, string?, string?, Exception?> _logDeleteRecordByNameAndTypeFailed =
        LoggerMessage.Define<string?, string?, string?>(LogLevel.Error, default, "Failed to delete {Type} record {Name} from zone {ZoneId}");

    private static readonly Action<ILogger, string?, string?, Exception?> _logDeleteRecordsByType =
        LoggerMessage.Define<string?, string?>(LogLevel.Information, default, "Deleting all {Type} records from zone {ZoneId}");

    private static readonly Action<ILogger, int, string?, string?, Exception?> _logDeletedRecords =
        LoggerMessage.Define<int, string?, string?>(LogLevel.Information, default, "Deleted {Count} {Type} records from zone {ZoneId}");

    private static readonly Action<ILogger, string?, string?, Exception?> _logDeleteRecordsByTypeFailed =
        LoggerMessage.Define<string?, string?>(LogLevel.Error, default, "Failed to delete all {Type} records from zone {ZoneId}");

    private readonly ICloudflareClientUtil _clientUtil;
    private readonly ILogger<CloudflareDnsRecordsUtil> _logger;

    public CloudflareDnsRecordsUtil(ICloudflareClientUtil client, ILogger<CloudflareDnsRecordsUtil> logger)
    {
        _clientUtil = client;
        _logger = logger;
    }

    public async ValueTask<DnsRecordsDnsResponseSingle> AddARecord(string zoneId, string name, string content, int ttl = 1, bool proxied = true,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(zoneId);
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentException.ThrowIfNullOrEmpty(content);

        _logAddARecord(_logger, zoneId, name, content, null);

        var record = new DnsRecordsDnsRecordBatchPost
        {
            DnsRecordsDnsRecordWithoutData = new DnsRecordsDnsRecordWithoutData
            {
                Name = name,
                Content = content,
                Ttl = new DnsRecordsTtl { Double = ttl },
                Proxied = proxied,
                PrivateRouting = null,
                // Kiota types this nested union discriminator as AType; preserve the requested wire literal.
                AdditionalData = new Dictionary<string, object> { ["type"] = "A" }
            }
        };

        return await AddRecord(zoneId, record, "A", name, cancellationToken).NoSync();
    }

    public async ValueTask<DnsRecordsDnsResponseSingle> AddCnameRecord(string zoneId, string name, string content, int ttl = 1, bool proxied = true,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(zoneId);
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentException.ThrowIfNullOrEmpty(content);

        _logAddCnameRecord(_logger, zoneId, name, content, null);

        var record = new DnsRecordsDnsRecordBatchPost
        {
            DnsRecordsDnsRecordWithoutData = new DnsRecordsDnsRecordWithoutData
            {
                Name = name,
                Content = content,
                Ttl = new DnsRecordsTtl { Double = ttl },
                Proxied = proxied,
                PrivateRouting = null,
                // Kiota types this nested union discriminator as AType; preserve the requested wire literal.
                AdditionalData = new Dictionary<string, object> { ["type"] = "CNAME" }
            }
        };

        return await AddRecord(zoneId, record, "CNAME", name, cancellationToken).NoSync();
    }

    public async ValueTask<DnsRecordsDnsResponseSingle> AddTxtRecord(string zoneId, string name, string content, int ttl = 1,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(zoneId);
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentException.ThrowIfNullOrEmpty(content);

        _logAddTxtRecord(_logger, zoneId, name, content, null);

        var record = new DnsRecordsDnsRecordBatchPost
        {
            DnsRecordsDnsRecordWithoutData = new DnsRecordsDnsRecordWithoutData
            {
                Name = name,
                Content = content,
                Ttl = new DnsRecordsTtl { Double = ttl },
                Proxied = false,
                PrivateRouting = null,
                // Kiota types this nested union discriminator as AType; preserve the requested wire literal.
                AdditionalData = new Dictionary<string, object> { ["type"] = "TXT" }
            }
        };

        return await AddRecord(zoneId, record, "TXT", name, cancellationToken).NoSync();
    }

    public async ValueTask<DnsRecordsDnsResponseSingle> AddMxRecord(string zoneId, string name, string content, int priority, int ttl = 1,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(zoneId);
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentException.ThrowIfNullOrEmpty(content);

        _logAddMxRecord(_logger, zoneId, name, content, priority, null);

        var record = new DnsRecordsDnsRecordBatchPost
        {
            DnsRecordsDnsRecordWithoutData = new DnsRecordsDnsRecordWithoutData
            {
                Name = name,
                Content = content,
                Ttl = new DnsRecordsTtl { Double = ttl },
                Proxied = false,
                PrivateRouting = null,
                Priority = priority,
                // Kiota types this nested union discriminator as AType; preserve the requested wire literal.
                AdditionalData = new Dictionary<string, object> { ["type"] = "MX" }
            }
        };

        return await AddRecord(zoneId, record, "MX", name, cancellationToken).NoSync();
    }

    private async ValueTask<DnsRecordsDnsResponseSingle> AddRecord(string zoneId, DnsRecordsDnsRecordBatchPost record, string type, string name, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(zoneId);
        ArgumentNullException.ThrowIfNull(record);

        IRequestAdapter adapter = await _clientUtil.GetRequestAdapter(cancellationToken).NoSync();

        try
        {
            Dns_recordsRequestBuilder dnsRecords = BuildDnsRecords(adapter, zoneId);
            DnsRecordsDnsResponseSingle? result = await dnsRecords.PostAsync(record, null, cancellationToken).NoSync();
            _logAddRecordSucceeded(_logger, type, zoneId, name, null);
            return result ?? throw new InvalidOperationException("Cloudflare returned an empty response after creating the DNS record.");
        }
        catch (Exception ex)
        {
            _logAddRecordFailed(_logger, type, zoneId, name, ex);
            throw;
        }
    }

    public async ValueTask DeleteRecordById(string zoneId, string recordId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(zoneId);
        ArgumentNullException.ThrowIfNull(recordId);

        _logDeleteRecordById(_logger, recordId, zoneId, null);

        IRequestAdapter adapter = await _clientUtil.GetRequestAdapter(cancellationToken).NoSync();

        try
        {
            WithDnsRecordItemRequestBuilder dnsRecords = BuildDnsRecord(adapter, zoneId, recordId);
            await dnsRecords.DeleteAsync(cancellationToken: cancellationToken).NoSync();
            _logDeleteRecordByIdSucceeded(_logger, recordId, zoneId, null);
        }
        catch (Exception ex)
        {
            _logDeleteRecordByIdFailed(_logger, recordId, zoneId, ex);
            throw;
        }
    }

    public async ValueTask DeleteRecordByNameAndType(string zoneId, string name, string type, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(zoneId);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(type);

        _logDeleteRecordByNameAndType(_logger, type, name, zoneId, null);

        IRequestAdapter adapter = await _clientUtil.GetRequestAdapter(cancellationToken);

        try
        {
            Dns_recordsRequestBuilder dnsRecords = BuildDnsRecords(adapter, zoneId);
            DnsRecordsDnsResponseList? records = await dnsRecords.GetAsync(cancellationToken: cancellationToken).NoSync();

            if (records?.Result == null)
            {
                _logDeleteRecordByNameAndTypeWarning(_logger, zoneId, null);
                return;
            }

            string? recordId = null;
            foreach (DnsRecordsDnsRecordResponse record in records.Result)
            {
                if (!string.Equals(record.Type, type, StringComparison.OrdinalIgnoreCase)) continue;
                (string? recordName, string? id) = GetIdentity(record);
                if (!string.Equals(recordName, name, StringComparison.OrdinalIgnoreCase)) continue;
                recordId = id ?? throw new InvalidOperationException($"Record ID is null for {type} record {name} in zone {zoneId}");
                break;
            }

            if (recordId == null)
            {
                _logRecordNotFound(_logger, type, name, zoneId, null);
                return;
            }

            await DeleteRecordById(zoneId, recordId, cancellationToken).NoSync();
        }
        catch (Exception ex)
        {
            _logDeleteRecordByNameAndTypeFailed(_logger, type, name, zoneId, ex);
            throw;
        }
    }

    public async ValueTask DeleteRecordsByType(string zoneId, string type, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(zoneId);
        ArgumentNullException.ThrowIfNull(type);

        _logDeleteRecordsByType(_logger, type, zoneId, null);

        IRequestAdapter adapter = await _clientUtil.GetRequestAdapter(cancellationToken).NoSync();

        try
        {
            Dns_recordsRequestBuilder dnsRecords = BuildDnsRecords(adapter, zoneId);
            List<string>? recordIds = null;
            var page = 1;
            Action<RequestConfiguration<Dns_recordsRequestBuilder.Dns_recordsRequestBuilderGetQueryParameters>> configurePage = config =>
            {
                config.QueryParameters.Page = page;
                config.QueryParameters.PerPage = 100;
            };

            while (true)
            {
                DnsRecordsDnsResponseList? records = await dnsRecords.GetAsync(configurePage, cancellationToken).NoSync();

                if (records?.Result is not { } pageRecords || pageRecords.Count == 0)
                    break;

                foreach (DnsRecordsDnsRecordResponse record in pageRecords)
                    if (string.Equals(record.Type, type, StringComparison.OrdinalIgnoreCase) && GetIdentity(record).Id is string id)
                        (recordIds ??= new List<string>()).Add(id);

                double? totalPages = records.ResultInfo?.TotalPages;

                if (totalPages.HasValue ? page >= totalPages.Value : pageRecords.Count < 100)
                    break;

                page++;
            }

            if (recordIds is not null)
            {
                foreach (string recordId in recordIds)
                    await DeleteRecordById(zoneId, recordId, cancellationToken).NoSync();
            }

            _logDeletedRecords(_logger, recordIds?.Count ?? 0, type, zoneId, null);
        }
        catch (Exception ex)
        {
            _logDeleteRecordsByTypeFailed(_logger, type, zoneId, ex);
            throw;
        }
    }

    // The client exposes name and id on each concrete DNS variant. Keep a wire fallback for new types.
    private static (string? Name, string? Id) GetIdentity(DnsRecordsDnsRecordResponse record) => record switch
    {
        DnsRecordsDnsRecordResponseAnyOf1OneOf1Variant item => (item.Name, item.Id),
        DnsRecordsDnsRecordResponseAnyOf1OneOf2Variant item => (item.Name, item.Id),
        DnsRecordsDnsRecordResponseAnyOf1OneOf3Variant item => (item.Name, item.Id),
        DnsRecordsDnsRecordResponseAnyOf1OneOf4Variant item => (item.Name, item.Id),
        DnsRecordsDnsRecordResponseAnyOf1OneOf5Variant item => (item.Name, item.Id),
        DnsRecordsDnsRecordResponseAnyOf1OneOf6Variant item => (item.Name, item.Id),
        DnsRecordsDnsRecordResponseAnyOf1OneOf7Variant item => (item.Name, item.Id),
        DnsRecordsDnsRecordResponseAnyOf1OneOf8Variant item => (item.Name, item.Id),
        DnsRecordsDnsRecordResponseAnyOf2OneOf1Variant item => (item.Name, item.Id),
        DnsRecordsDnsRecordResponseAnyOf2OneOf2Variant item => (item.Name, item.Id),
        DnsRecordsDnsRecordResponseAnyOf2OneOf3Variant item => (item.Name, item.Id),
        DnsRecordsDnsRecordResponseAnyOf2OneOf4Variant item => (item.Name, item.Id),
        DnsRecordsDnsRecordResponseAnyOf2OneOf5Variant item => (item.Name, item.Id),
        DnsRecordsDnsRecordResponseAnyOf2OneOf6Variant item => (item.Name, item.Id),
        DnsRecordsDnsRecordResponseAnyOf2OneOf7Variant item => (item.Name, item.Id),
        DnsRecordsDnsRecordResponseAnyOf2OneOf8Variant item => (item.Name, item.Id),
        DnsRecordsDnsRecordResponseAnyOf2OneOf9Variant item => (item.Name, item.Id),
        DnsRecordsDnsRecordResponseAnyOf2OneOf10Variant item => (item.Name, item.Id),
        DnsRecordsDnsRecordResponseAnyOf2OneOf11Variant item => (item.Name, item.Id),
        DnsRecordsDnsRecordResponseAnyOf2OneOf12Variant item => (item.Name, item.Id),
        DnsRecordsDnsRecordResponseAnyOf2OneOf13Variant item => (item.Name, item.Id),
        _ => ReadUnknownIdentity(record)
    };

    private static (string? Name, string? Id) ReadUnknownIdentity(DnsRecordsDnsRecordResponse record)
    {
        using var writer = new Microsoft.Kiota.Serialization.Json.JsonSerializationWriter();
        writer.WriteObjectValue(null, record);
        using var stream = writer.GetSerializedContent();
        using JsonDocument document = JsonDocument.Parse(stream);
        return (Field("name"), Field("id"));

        string? Field(string key) => document.RootElement.TryGetProperty(key, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() : null;
    }

    public ValueTask RemoveARecord(string zoneId, string name, CancellationToken cancellationToken = default)
    {
        return DeleteRecordByNameAndType(zoneId, name, "A", cancellationToken);
    }

    public ValueTask RemoveCnameRecord(string zoneId, string name, CancellationToken cancellationToken = default)
    {
        return DeleteRecordByNameAndType(zoneId, name, "CNAME", cancellationToken);
    }

    public ValueTask RemoveTxtRecord(string zoneId, string name, CancellationToken cancellationToken = default)
    {
        return DeleteRecordByNameAndType(zoneId, name, "TXT", cancellationToken);
    }

    public ValueTask RemoveMxRecord(string zoneId, string name, CancellationToken cancellationToken = default)
    {
        return DeleteRecordByNameAndType(zoneId, name, "MX", cancellationToken);
    }

    internal static Dns_recordsRequestBuilder BuildDnsRecords(IRequestAdapter adapter, string zoneId)
    {
        string baseUrl = adapter.BaseUrl ?? throw new InvalidOperationException("The Cloudflare request adapter has no base URL.");
        return new Dns_recordsRequestBuilder(new Dictionary<string, object> { ["baseurl"] = baseUrl, ["zoneId"] = zoneId }, adapter);
    }

    internal static WithDnsRecordItemRequestBuilder BuildDnsRecord(IRequestAdapter adapter, string zoneId, string dnsRecordId)
    {
        string baseUrl = adapter.BaseUrl ?? throw new InvalidOperationException("The Cloudflare request adapter has no base URL.");
        return new WithDnsRecordItemRequestBuilder(new Dictionary<string, object> { ["baseurl"] = baseUrl, ["zoneId"] = zoneId, ["dnsRecordId"] = dnsRecordId }, adapter);
    }
}
