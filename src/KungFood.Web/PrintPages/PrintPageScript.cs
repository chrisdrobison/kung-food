using System.Security.Cryptography;
using System.Text;

namespace KungFood.Web.PrintPages;

/// <summary>The one inline script of the print page, the Print button's, and the hash its content security policy allows it by.</summary>
internal static class PrintPageScript
{
    public const string Js =
        "document.getElementById('print').addEventListener('click',function(){window.print()})";

    public static string Hash { get; } =
        "sha256-" + Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(Js)));
}
