using System.Net;
using Kerko.Http;
using Microsoft.AspNetCore.Http;
using NUnit.Framework;

namespace Kerko.Tests;

[TestFixture]
public class ClientInfoTests
{
    [TestCase(null, null, "192.0.2.1")]
    [TestCase(null, "192.0.2.2, 192.0.2.3", "192.0.2.2")]
    [TestCase("192.0.2.4", "192.0.2.2", "192.0.2.4")]
    public void ProxyMustOverwriteSpoofableHeaders(string? client, string? forwarded, string expected)
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse("192.0.2.1");
        context.Request.Headers["X-Client-IP"] = client;
        context.Request.Headers["X-Forwarded-For"] = forwarded;
        Assert.That(ClientInfo.GetClientIpAddress(context.Request), Is.EqualTo(expected));
    }
}
