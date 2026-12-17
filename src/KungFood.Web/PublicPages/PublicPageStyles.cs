using System.Security.Cryptography;
using System.Text;

namespace KungFood.Web.PublicPages;

/// <summary>The one inline stylesheet of every public page, and the hash its content security policy allows it by.</summary>
internal static class PublicPageStyles
{
    public const string Css = """
        :root{color-scheme:light dark;--ground:#fbfcfa;--surface:#fff;--sunken:#eff2ed;--line:#dfe5df;--ink:#141d18;--muted:#56635b;--soft:#e3efe8;--link:#2b5947}
        @media(prefers-color-scheme:dark){:root{--ground:#101412;--surface:#171c19;--sunken:#1f2622;--line:#2a332e;--ink:#eef2ef;--muted:#a3afa8;--soft:#1d3a2c;--link:#9fd9bc}}
        *,::before,::after{box-sizing:border-box}
        body{margin:0;background:var(--ground);color:var(--ink);font:1rem/1.6 system-ui,-apple-system,"Segoe UI",Roboto,"Helvetica Neue",Arial,sans-serif;min-height:100vh;display:flex;flex-direction:column}
        main{flex:1}
        .wrap{width:100%;max-width:68rem;margin:0 auto;padding:0 1rem}
        h1,h2,h3{line-height:1.2;margin:0;overflow-wrap:anywhere}
        h1{font-size:clamp(1.75rem,6vw,2.5rem);letter-spacing:-.01em}
        h2{font-size:1.35rem}
        h3{font-size:1.05rem;margin:1.25rem 0 .5rem}
        a{color:var(--link)}
        a:focus-visible{outline:3px solid var(--ink);outline-offset:3px;border-radius:2px}
        .band{background:var(--soft);border-bottom:1px solid var(--line)}
        .band .wrap{padding-top:2.5rem;padding-bottom:2rem}
        .lede{max-width:40rem;margin:.75rem 0 0;white-space:pre-line;overflow-wrap:anywhere}
        .meta{margin:.75rem 0 0;color:var(--muted)}
        .grid{list-style:none;margin:2rem auto;padding:0 1rem;max-width:68rem;display:grid;gap:1.25rem;grid-template-columns:repeat(auto-fill,minmax(min(100%,14.5rem),1fr))}
        .card{background:var(--surface);border:1px solid var(--line);border-radius:.75rem;overflow:hidden}
        .card a{display:block;height:100%;color:inherit;text-decoration:none}
        .card a:hover h2,.card a:hover h3{text-decoration:underline}
        .card a:focus-visible{outline-offset:-3px}
        .card h2,.card h3{font-size:1.05rem;margin:0;padding:.75rem 1rem 1rem}
        .part{max-width:68rem;margin:2.5rem auto 0;padding:0 1rem}
        .part+.grid{margin-top:1rem}
        .card img,.card .none{display:block;width:100%;height:auto;aspect-ratio:4/3;object-fit:cover;background:var(--sunken)}
        @media(max-width:30rem){.card .none{display:none}}
        .empty{margin:2.5rem auto;color:var(--muted)}
        .back{display:inline-block;margin:1.25rem 0 0}
        .head{padding:1rem 0 0}
        .facts{display:flex;flex-wrap:wrap;gap:.25rem 1.5rem;margin:1rem 0 0;padding:0}
        .facts div{display:flex;gap:.4rem}
        .facts dt{color:var(--muted)}
        .facts dd{margin:0;font-weight:600}
        .hero{margin:1.5rem 0 0}
        .hero img{display:block;width:100%;height:auto;max-height:30rem;object-fit:cover;border-radius:.75rem;background:var(--sunken)}
        .cols{display:grid;gap:2rem 3rem;margin:2rem 0}
        @media(min-width:48rem){.cols{grid-template-columns:minmax(0,5fr) minmax(0,7fr)}}
        .cols h2{margin-bottom:.5rem}
        .ingredients{list-style:none;margin:0;padding:0}
        .ingredients li{padding:.4rem 0;border-bottom:1px solid var(--line);overflow-wrap:anywhere}
        .steps{margin:0;padding:0;list-style:none;counter-reset:step}
        .steps li{counter-increment:step;position:relative;padding:.4rem 0 .4rem 2.5rem;white-space:pre-line;overflow-wrap:anywhere}
        .steps li::before{content:counter(step);position:absolute;left:0;top:.45rem;width:1.75rem;height:1.75rem;border-radius:50%;background:var(--soft);display:grid;place-items:center;font-size:.875rem;font-weight:700}
        .notes{margin:0 0 2rem;padding:1rem 1.25rem;background:var(--surface);border:1px solid var(--line);border-radius:.75rem}
        .notes p{margin:.25rem 0;white-space:pre-line;overflow-wrap:anywhere}
        .source{margin:0 0 2rem;color:var(--muted)}
        footer{padding:1.5rem 1rem;text-align:center;color:var(--muted);font-size:.875rem;border-top:1px solid var(--line)}
        .gone{padding:4rem 1rem;max-width:36rem;margin:0 auto}
        .gone p{color:var(--muted);margin:.75rem 0 0}
        """;

    public static string Hash { get; } =
        "sha256-" + Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(Css)));

    public static string ContentSecurityPolicy { get; } =
        $"default-src 'none'; img-src 'self'; style-src '{Hash}'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'";
}
