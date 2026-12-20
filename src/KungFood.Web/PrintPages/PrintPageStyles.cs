using System.Security.Cryptography;
using System.Text;

namespace KungFood.Web.PrintPages;

/// <summary>The one inline stylesheet of the print page, and the content security policy that allows it and the page's script by hash.</summary>
internal static class PrintPageStyles
{
    public const string Css = """
        :root{color-scheme:light}
        *,::before,::after{box-sizing:border-box}
        body{margin:0;background:#eee;color:#000;font:11pt/1.5 system-ui,-apple-system,"Segoe UI",Roboto,"Helvetica Neue",Arial,sans-serif}
        h1,h2,h3,h4{line-height:1.2;margin:0;overflow-wrap:anywhere}
        h1{font-size:2.5rem}
        h2{font-size:1.6rem}
        h3{font-size:1.1rem;margin:1rem 0 .4rem}
        h4{font-size:1rem;margin:.75rem 0 .3rem}
        a{color:inherit}
        .bar{display:flex;flex-wrap:wrap;align-items:center;gap:.5rem 1.25rem;padding:.75rem 1rem;background:#fff;border-bottom:1px solid #ccc}
        .bar button{font:inherit;font-weight:600;padding:.4rem 1.1rem;border:1px solid #000;border-radius:.4rem;background:#000;color:#fff;cursor:pointer}
        .bar p{margin:0;color:#444;flex-basis:100%}
        .title,.contents,.recipe{max-width:48rem;margin:1.5rem auto;padding:2.5rem;background:#fff;border:1px solid #ccc}
        .title{min-height:30rem;display:flex;flex-direction:column;justify-content:center;text-align:center}
        .lede{margin:1rem 0 0;white-space:pre-line;overflow-wrap:anywhere}
        .count{margin:1rem 0 0;color:#444}
        .contents ol{list-style:none;margin:.5rem 0 0;padding:0}
        .contents li{padding:.2rem 0}
        .contents a{text-decoration:none}
        .contents a span,.recipe h2 span{display:inline-block;min-width:2rem;color:#444}
        .part{font-size:1.1rem;margin:0 0 1.5rem;padding-bottom:.4rem;border-bottom:2px solid #000;text-transform:uppercase;letter-spacing:.05em}
        .facts{display:flex;flex-wrap:wrap;gap:.25rem 1.5rem;margin:.75rem 0 0;padding:0;break-inside:avoid}
        .facts div{display:flex;gap:.4rem}
        .facts dt{color:#444}
        .facts dd{margin:0;font-weight:600}
        .head{break-inside:avoid}
        .photo{display:block;width:100%;height:auto;max-height:8cm;object-fit:cover;margin:1rem 0 0}
        .cols{display:grid;gap:1rem 2rem;margin:1.25rem 0 0}
        @media(min-width:48rem){.cols{grid-template-columns:minmax(0,5fr) minmax(0,7fr)}}
        .cols h3:first-child{margin-top:0}
        .ingredients{list-style:none;margin:0;padding:0}
        .ingredients li,.steps li{break-inside:avoid;overflow-wrap:anywhere}
        .ingredients li{padding:.2rem 0}
        .steps{margin:0;padding:0 0 0 1.5rem}
        .steps li{padding:.2rem 0;white-space:pre-line}
        .notes{margin:1.25rem 0 0}
        .notes p{margin:.2rem 0;white-space:pre-line;overflow-wrap:anywhere}
        .source{margin:1rem 0 0;color:#444}
        @page{margin:18mm}
        @media print{
        body{background:#fff}
        .bar{display:none}
        .title,.contents,.recipe{max-width:none;margin:0;padding:0;border:0}
        .title{min-height:0;height:80vh;break-after:page}
        .contents{break-after:page}
        .recipe+.recipe{break-before:page}
        }
        """;

    public static string Hash { get; } =
        "sha256-" + Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(Css)));

    public static string ContentSecurityPolicy { get; } =
        $"default-src 'none'; img-src 'self'; style-src '{Hash}'; script-src '{PrintPageScript.Hash}'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'";
}
