using System.Net;
using KungFood.DataSources.PageFetcher;

namespace KungFood.PageFetcher.Tests;

public class ClassifyingAddresses
{
    [Test]
    [Arguments("0.0.0.0")]
    [Arguments("0.1.2.3")]
    [Arguments("10.0.0.1")]
    [Arguments("10.255.255.255")]
    [Arguments("100.64.0.1")]
    [Arguments("100.127.255.254")]
    [Arguments("127.0.0.1")]
    [Arguments("127.255.255.254")]
    [Arguments("169.254.0.1")]
    [Arguments("169.254.169.254")]
    [Arguments("172.16.0.1")]
    [Arguments("172.31.255.255")]
    [Arguments("192.0.0.1")]
    [Arguments("192.0.2.1")]
    [Arguments("192.168.0.1")]
    [Arguments("192.168.255.255")]
    [Arguments("198.18.0.1")]
    [Arguments("198.19.255.255")]
    [Arguments("198.51.100.7")]
    [Arguments("203.0.113.7")]
    [Arguments("224.0.0.1")]
    [Arguments("239.255.255.250")]
    [Arguments("240.0.0.1")]
    [Arguments("255.255.255.255")]
    [Arguments("::")]
    [Arguments("::1")]
    [Arguments("fe80::1")]
    [Arguments("febf::1")]
    [Arguments("fc00::1")]
    [Arguments("fd00:ec2::254")]
    [Arguments("fdff::1")]
    [Arguments("ff02::1")]
    [Arguments("ff00::")]
    [Arguments("2001:db8::1")]
    [Arguments("2001::1")]
    [Arguments("::ffff:127.0.0.1")]
    [Arguments("::ffff:10.1.2.3")]
    [Arguments("::ffff:169.254.169.254")]
    [Arguments("::ffff:192.168.1.1")]
    [Arguments("::ffff:100.64.0.1")]
    [Arguments("::127.0.0.1")]
    [Arguments("::8.8.8.8")]
    [Arguments("64:ff9b::7f00:1")]
    [Arguments("64:ff9b::a9fe:a9fe")]
    [Arguments("2002:7f00:1::")]
    [Arguments("2002:a9fe:a9fe::1")]
    [Arguments("100::1")]
    public async Task A_non_public_address_is_refused(string text)
    {
        await Assert.That(AddressPolicy.IsPublic(IPAddress.Parse(text))).IsFalse();
    }

    [Test]
    [Arguments("1.1.1.1")]
    [Arguments("8.8.8.8")]
    [Arguments("100.63.255.255")]
    [Arguments("100.128.0.1")]
    [Arguments("172.15.255.255")]
    [Arguments("172.32.0.1")]
    [Arguments("169.253.0.1")]
    [Arguments("192.0.1.1")]
    [Arguments("192.169.0.1")]
    [Arguments("198.17.255.255")]
    [Arguments("198.20.0.1")]
    [Arguments("203.0.114.1")]
    [Arguments("223.255.255.254")]
    [Arguments("2606:4700:4700::1111")]
    [Arguments("2001:4860:4860::8888")]
    [Arguments("2a00:1450:4001:800::200e")]
    [Arguments("::ffff:8.8.8.8")]
    [Arguments("64:ff9b::808:808")]
    [Arguments("2002:808:808::1")]
    public async Task A_public_address_is_allowed(string text)
    {
        await Assert.That(AddressPolicy.IsPublic(IPAddress.Parse(text))).IsTrue();
    }

    [Test]
    [Arguments("127.0.0.1", true)]
    [Arguments("127.8.9.10", true)]
    [Arguments("::1", true)]
    [Arguments("::ffff:127.0.0.1", true)]
    [Arguments("10.0.0.1", false)]
    [Arguments("169.254.169.254", false)]
    [Arguments("8.8.8.8", false)]
    [Arguments("::ffff:10.0.0.1", false)]
    public async Task Only_the_loopback_forms_count_as_loopback(string text, bool loopback)
    {
        await Assert.That(AddressPolicy.IsLoopback(IPAddress.Parse(text))).IsEqualTo(loopback);
    }
}
