using Microsoft.Extensions.Logging;
using Soenneker.Cloudflare.DnsRecords.Abstract;
using Soenneker.Cloudflare.OpenApiClient;
using Soenneker.Cloudflare.OpenApiClient.Models;
using Soenneker.Cloudflare.OpenApiClient.Zones.Item.Dns_records;
using Soenneker.Cloudflare.OpenApiClient.Zones.Item.Dns_records.Item;
using Soenneker.Cloudflare.Utils.Client.Abstract;
using Soenneker.Extensions.Task;
using Soenneker.Extensions.ValueTask;
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Soenneker.Cloudflare.DnsRecords;

/// <inheritdoc cref="ICloudflareDnsRecordsUtil" />
public sealed class CloudflareDnsRecordsUtil : ICloudflareDnsRecordsUtil
{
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

        _logger.LogInformation("Adding A record for zone {ZoneId}: {Name} -> {Content}", zoneId, name, content);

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

        _logger.LogInformation("Adding CNAME record for zone {ZoneId}: {Name} -> {Content}", zoneId, name, content);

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

        _logger.LogInformation("Adding TXT record for zone {ZoneId}: {Name} -> {Content}", zoneId, name, content);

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

        _logger.LogInformation("Adding MX record for zone {ZoneId}: {Name} -> {Content} (Priority: {Priority})", zoneId, name, content, priority);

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

        CloudflareOpenApiClient client = await _clientUtil.Get(cancellationToken).NoSync();

        try
        {
            Dns_recordsRequestBuilder? dnsRecords = client.Zones[zoneId].Dns_records;
            DnsRecordsDnsResponseSingle? result = await dnsRecords.PostAsync(record, null, cancellationToken).NoSync();
            _logger.LogInformation("Successfully added {Type} record for zone {ZoneId}: {Name}", type, zoneId, name);
            return result ?? throw new InvalidOperationException("Cloudflare returned an empty response after creating the DNS record.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to add {Type} record for zone {ZoneId}: {Name}", type, zoneId, name);
            throw;
        }
    }

    public async ValueTask DeleteRecordById(string zoneId, string recordId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(zoneId);
        ArgumentNullException.ThrowIfNull(recordId);

        _logger.LogInformation("Deleting DNS record {RecordId} from zone {ZoneId}", recordId, zoneId);

        CloudflareOpenApiClient client = await _clientUtil.Get(cancellationToken).NoSync();

        try
        {
            WithDnsRecordItemRequestBuilder dnsRecords = client.Zones[zoneId].Dns_records[recordId];
            await dnsRecords.DeleteAsync(cancellationToken: cancellationToken).NoSync();
            _logger.LogInformation("Successfully deleted DNS record {RecordId} from zone {ZoneId}", recordId, zoneId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to delete DNS record {RecordId} from zone {ZoneId}", recordId, zoneId);
            throw;
        }
    }

    public async ValueTask DeleteRecordByNameAndType(string zoneId, string name, string type, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(zoneId);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(type);

        _logger.LogInformation("Deleting {Type} record {Name} from zone {ZoneId}", type, name, zoneId);

        CloudflareOpenApiClient client = await _clientUtil.Get(cancellationToken);

        try
        {
            Dns_recordsRequestBuilder dnsRecords = client.Zones[zoneId].Dns_records;
            DnsRecordsDnsResponseList? records = await dnsRecords.GetAsync(cancellationToken: cancellationToken).NoSync();

            if (records?.Result == null)
            {
                _logger.LogWarning("No DNS records found in zone {ZoneId}", zoneId);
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
                _logger.LogWarning("No {Type} record found with name {Name} in zone {ZoneId}", type, name, zoneId);
                return;
            }

            await DeleteRecordById(zoneId, recordId, cancellationToken).NoSync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to delete {Type} record {Name} from zone {ZoneId}", type, name, zoneId);
            throw;
        }
    }

    public async ValueTask DeleteRecordsByType(string zoneId, string type, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(zoneId);
        ArgumentNullException.ThrowIfNull(type);

        _logger.LogInformation("Deleting all {Type} records from zone {ZoneId}", type, zoneId);

        CloudflareOpenApiClient client = await _clientUtil.Get(cancellationToken).NoSync();

        try
        {
            Dns_recordsRequestBuilder dnsRecords = client.Zones[zoneId].Dns_records;
            var recordIds = new List<string>();
            var page = 1;

            while (true)
            {
                DnsRecordsDnsResponseList? records = await dnsRecords.GetAsync(config =>
                {
                    config.QueryParameters.Page = page;
                    config.QueryParameters.PerPage = 100;
                }, cancellationToken).NoSync();

                if (records?.Result is not { } pageRecords || pageRecords.Count == 0)
                    break;

                foreach (DnsRecordsDnsRecordResponse record in pageRecords)
                    if (string.Equals(record.Type, type, StringComparison.OrdinalIgnoreCase) && GetIdentity(record).Id is string id)
                        recordIds.Add(id);

                double? totalPages = records.ResultInfo?.TotalPages;

                if (totalPages.HasValue ? page >= totalPages.Value : pageRecords.Count < 100)
                    break;

                page++;
            }

            foreach (string recordId in recordIds)
                await DeleteRecordById(zoneId, recordId, cancellationToken).NoSync();

            _logger.LogInformation("Deleted {Count} {Type} records from zone {ZoneId}", recordIds.Count, type, zoneId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to delete all {Type} records from zone {ZoneId}", type, zoneId);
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
}
