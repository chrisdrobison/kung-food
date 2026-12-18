using System.Security.Cryptography;
using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection;

namespace KungFood.Web.Tests;

public class DataProtectionKeys
{
    [Test]
    public async Task A_value_protected_before_a_restart_is_read_after_it()
    {
        using var before = new StoredKeysSite();
        var protectedValue = before.Protector.Protect("a cookie");
        var kept = before.Kept.Select(k => k.Element).ToList();

        using var after = new StoredKeysSite(kept);

        await Assert.That(kept.Count).IsEqualTo(1);
        await Assert.That(after.Protector.Unprotect(protectedValue)).IsEqualTo("a cookie");
        await Assert.That(after.Kept).IsEmpty();
    }

    [Test]
    public async Task A_key_is_kept_sealed_so_the_database_alone_holds_no_secret()
    {
        using var site = new StoredKeysSite();
        site.Protector.Protect("a cookie");

        var kept = site.Kept.Single();
        var element = XElement.Parse(kept.Element);

        await Assert.That(kept.Name).StartsWith("key-");
        await Assert.That(kept.Element).DoesNotContain("masterKey");
        await Assert.That(element.Descendants("sealed").Count()).IsEqualTo(1);
        await Assert.That(element.Descendants("value").Count()).IsEqualTo(0);
    }

    [Test]
    public async Task A_host_with_another_secret_cannot_read_the_keys_but_makes_its_own()
    {
        using var first = new StoredKeysSite();
        var protectedValue = first.Protector.Protect("a cookie");

        using var other = new StoredKeysSite(
            first.Kept.Select(k => k.Element),
            dataProtectionKeySecret: "another data protection secret of the web tests, long enough"
        );

        await Assert
            .That(() => other.Protector.Unprotect(protectedValue))
            .Throws<CryptographicException>();
        var own = other.Protector.Protect("another cookie");
        await Assert.That(other.Protector.Unprotect(own)).IsEqualTo("another cookie");
    }
}
