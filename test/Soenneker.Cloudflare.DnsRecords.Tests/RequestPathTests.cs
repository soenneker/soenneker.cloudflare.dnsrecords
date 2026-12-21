using System;
using Microsoft.Kiota.Abstractions.Authentication;
using Microsoft.Kiota.Http.HttpClientLibrary;

namespace Soenneker.Cloudflare.DnsRecords.Tests;

public sealed class RequestPathTests
{
    [Test]
    public void Builders_preserve_the_configured_base_url_and_path_parameters()
    {
        using var adapter = new HttpClientRequestAdapter(new AnonymousAuthenticationProvider()) { BaseUrl = "https://example.invalid/custom" };

        Uri dnsRecords = CloudflareDnsRecordsUtil.BuildDnsRecords(adapter, "abc-123").ToGetRequestInformation().URI;
        if (dnsRecords.AbsoluteUri != "https://example.invalid/custom/zones/abc-123/dns_records")
            throw new InvalidOperationException($"Unexpected request URI {dnsRecords}");

        Uri dnsRecord = CloudflareDnsRecordsUtil.BuildDnsRecord(adapter, "abc-123", "rec").ToGetRequestInformation().URI;
        if (dnsRecord.AbsoluteUri != "https://example.invalid/custom/zones/abc-123/dns_records/rec")
            throw new InvalidOperationException($"Unexpected request URI {dnsRecord}");
    }
}
