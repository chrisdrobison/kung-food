using System.Security.Cryptography;
using System.Text;

namespace KungFood.Web.PublicPages;

/// <summary>The one inline stylesheet of every public page, and the hash its content security policy allows it by.</summary>
/// <remarks>The variables are those of the web app's <c>theme.css</c>, by name and value.</remarks>
internal static class PublicPageStyles
{
    private const string Rules = """
        :root{color-scheme:light dark;--kf-ground:#ffffff;--kf-ink:#131a16;--kf-muted:#56635b;--kf-tint:#f1f4f0;--kf-line:#dfe5df;--kf-link:#173f30;--kf-cook-text:#c2401c;--kf-cover-citrus:#f2b632;--kf-cover-citrus-ink:#5c3f00;--kf-cover-mushroom:#5d7a5f;--kf-cover-mushroom-ink:#f3f7ef;--kf-cover-fish:#2f6f86;--kf-cover-fish-ink:#e2f3f8;--kf-cover-bowl:#9c4a2f;--kf-cover-bowl-ink:#ffeede;--kf-cover-loaf:#d9b98a;--kf-cover-loaf-ink:#4f3312;--kf-cover-cake:#dba6ad;--kf-cover-cake-ink:#54202c;--kf-cover-poultry:#c98a3c;--kf-cover-poultry-ink:#3a2204;--kf-cover-meat:#7d2f35;--kf-cover-meat-ink:#fbe6e4;--kf-cover-leaf:#3c6b45;--kf-cover-leaf-ink:#eaf5e6;--kf-cover-noodles:#e3c878;--kf-cover-noodles-ink:#4a3a08;--kf-cover-egg:#5c6b7d;--kf-cover-egg-ink:#f1f4f8;--kf-cover-root:#d9773a;--kf-cover-root-ink:#351903;--kf-cover-cup:#6b5a86;--kf-cover-cup-ink:#f1ecf8;--kf-book-green:#173f30;--kf-book-green-ink:#ffffff;--kf-book-rust:#7a2e17;--kf-book-rust-ink:#ffffff;--kf-book-saffron:#f2b632;--kf-book-saffron-ink:#1b1503;--kf-book-blue:#235c74;--kf-book-blue-ink:#ffffff;--kf-book-cream:#efe3cb;--kf-book-cream-ink:#1b1503;--kf-book-plum:#6b3a5b;--kf-book-plum-ink:#ffffff;--kf-book-spine:rgb(0 0 0 / 0.2);--kf-book-crease:rgb(255 255 255 / 0.22)}
        @media(prefers-color-scheme:dark){:root{--kf-ground:#111714;--kf-ink:#eef2ee;--kf-muted:#a9b7ae;--kf-tint:#1c2521;--kf-line:#2b3631;--kf-link:#8fd3b3;--kf-cook-text:#f59a76}}
        *,::before,::after{box-sizing:border-box}
        body{margin:0;background:var(--kf-ground);color:var(--kf-ink);font:1rem/1.45 "Inter Variable",system-ui,sans-serif;min-height:100vh;display:flex;flex-direction:column}
        main{flex:1}
        h1,h2,h3{font-family:"Bricolage Grotesque Variable",system-ui,sans-serif;font-weight:700;line-height:1.12;letter-spacing:-.015em;margin:0;overflow-wrap:anywhere}
        h1{font-weight:800}
        p,ul,ol,dl,dd{margin:0;padding:0}
        ul,ol{list-style:none}
        a{color:var(--kf-link)}
        a:focus-visible{outline:3px solid var(--kf-ink);outline-offset:3px;border-radius:4px}
        .cover{display:block;width:100%;height:100%}
        .cover svg{display:block;width:100%;height:100%}
        .cover-citrus{background:var(--kf-cover-citrus);color:var(--kf-cover-citrus-ink)}
        .cover-mushroom{background:var(--kf-cover-mushroom);color:var(--kf-cover-mushroom-ink)}
        .cover-fish{background:var(--kf-cover-fish);color:var(--kf-cover-fish-ink)}
        .cover-bowl{background:var(--kf-cover-bowl);color:var(--kf-cover-bowl-ink)}
        .cover-loaf{background:var(--kf-cover-loaf);color:var(--kf-cover-loaf-ink)}
        .cover-cake{background:var(--kf-cover-cake);color:var(--kf-cover-cake-ink)}
        .cover-poultry{background:var(--kf-cover-poultry);color:var(--kf-cover-poultry-ink)}
        .cover-meat{background:var(--kf-cover-meat);color:var(--kf-cover-meat-ink)}
        .cover-leaf{background:var(--kf-cover-leaf);color:var(--kf-cover-leaf-ink)}
        .cover-noodles{background:var(--kf-cover-noodles);color:var(--kf-cover-noodles-ink)}
        .cover-egg{background:var(--kf-cover-egg);color:var(--kf-cover-egg-ink)}
        .cover-root{background:var(--kf-cover-root);color:var(--kf-cover-root-ink)}
        .cover-cup{background:var(--kf-cover-cup);color:var(--kf-cover-cup-ink)}
        picture{display:block;width:100%;height:100%}
        picture img{display:block;width:100%;height:100%;object-fit:cover}
        .cookbook-head{background:var(--kf-tint)}
        .intro{max-width:70rem;margin:0 auto;padding:3rem 2.5rem;display:flex;align-items:center;gap:2.75rem}
        .words{flex:1;min-width:0}
        .cookbook-head h1{font-size:clamp(2.75rem,5.3vw,4.25rem);line-height:1;letter-spacing:-.03em}
        .cookbook-head h1.long{font-size:clamp(2rem,4vw,2.75rem);line-height:1.1}
        .lede{margin-top:.875rem;font-size:1.3125rem;white-space:pre-line;overflow-wrap:anywhere}
        .count{margin-top:.75rem;color:var(--kf-muted)}
        .book{container-type:inline-size;flex:none;width:13.125rem}
        .book-face{position:relative;display:flex;flex-direction:column;width:100%;aspect-ratio:3/4;overflow:hidden;border-radius:4px 10px 10px 4px}
        .book-name{flex:none;min-height:27%;padding:7.5cqw 6cqw 7.5cqw 13cqw;font-family:"Bricolage Grotesque Variable",system-ui,sans-serif;font-weight:800;font-size:min(12.5cqw,1.75rem);line-height:1.05;letter-spacing:-.02em}
        .book-name span{display:-webkit-box;-webkit-box-orient:vertical;-webkit-line-clamp:4;overflow:hidden;overflow-wrap:anywhere}
        .book-picture{position:relative;flex:1;min-height:0;overflow:hidden}
        .book-picture>*{position:absolute;inset:0}
        .book-spine{position:absolute;top:0;bottom:0;left:0;width:5.5cqw;background:var(--kf-book-spine);border-right:1px solid var(--kf-book-crease)}
        .book-green .book-face{background:var(--kf-book-green);color:var(--kf-book-green-ink)}
        .book-rust .book-face{background:var(--kf-book-rust);color:var(--kf-book-rust-ink)}
        .book-saffron .book-face{background:var(--kf-book-saffron);color:var(--kf-book-saffron-ink)}
        .book-blue .book-face{background:var(--kf-book-blue);color:var(--kf-book-blue-ink)}
        .book-cream .book-face{background:var(--kf-book-cream);color:var(--kf-book-cream-ink)}
        .book-plum .book-face{background:var(--kf-book-plum);color:var(--kf-book-plum-ink)}
        .body{max-width:70rem;margin:0 auto;padding:2.5rem 2.5rem 3.5rem;display:flex;flex-direction:column;gap:2.625rem}
        .part{font-size:1.625rem;margin-bottom:1rem}
        .empty{color:var(--kf-muted)}
        .grid{display:grid;grid-template-columns:repeat(auto-fill,minmax(13.4375rem,1fr));gap:1.875rem 1.5rem}
        .grid li{min-width:0}
        .grid a{display:block;color:inherit;text-decoration:none}
        .grid a:hover h2,.grid a:hover h3{text-decoration:underline}
        .thumb{aspect-ratio:4/3;overflow:hidden;border-radius:14px}
        .card-words{min-width:0;margin-top:.8125rem}
        .grid h2,.grid h3{font-size:1.1875rem;line-height:1.2;letter-spacing:-.01em}
        .time{margin-top:.25rem;font-size:.875rem;color:var(--kf-muted)}
        .recipe-head{display:grid;grid-template-columns:minmax(0,1fr);background:var(--kf-tint)}
        .recipe-words{padding:1rem;min-width:0}
        .back{display:inline-flex;align-items:center;gap:.3125rem;min-height:2.75rem;max-width:100%;font-size:.9375rem;font-weight:600;text-decoration:none}
        .back svg{flex:none;margin-left:-.25rem}
        .back span{min-width:0;overflow-wrap:anywhere}
        .back:hover span{text-decoration:underline}
        .recipe-head h1{margin-top:.25rem;font-size:2.125rem;line-height:1.05;letter-spacing:-.025em}
        .recipe-head h1.long{font-size:1.75rem}
        .facts{display:flex;flex-wrap:wrap;gap:.625rem 2rem;margin-top:1.125rem}
        .facts div{min-width:0}
        .facts dt{font-size:.875rem;color:var(--kf-muted)}
        .facts dd{margin-top:.125rem;font-size:1.125rem;font-weight:600;overflow-wrap:anywhere}
        .hero{order:-1;position:relative;width:100%;aspect-ratio:4/3;max-height:22rem;overflow:hidden}
        .hero>*{position:absolute;inset:0}
        .recipe-body{max-width:80rem;margin:0 auto;padding:1.5rem 1rem 2.5rem}
        .cols{display:grid;grid-template-columns:minmax(0,1fr);gap:2rem 3.25rem;align-items:start}
        .cols>section{min-width:0}
        .cols h2{font-size:1.75rem}
        .cols h3{margin-top:1.25rem;font-size:1.125rem}
        .ingredients{margin-top:.75rem}
        .ingredients li{display:grid;grid-template-columns:minmax(0,1fr);align-content:center;column-gap:.75rem;min-height:2.75rem;padding:.375rem 0;border-top:1px solid var(--kf-line);overflow-wrap:anywhere}
        .amounts li{grid-template-columns:5.25rem minmax(0,1fr)}
        .wide-amounts li{grid-template-columns:7.25rem minmax(0,1fr)}
        .amounts span{grid-column:2}
        .ingredients strong{font-weight:700}
        .method{counter-reset:step}
        .steps{display:flex;flex-direction:column;gap:1.375rem;margin-top:1rem}
        .steps li{counter-increment:step;display:grid;grid-template-columns:2rem minmax(0,1fr);column-gap:1rem;font-size:1.125rem;line-height:1.5;white-space:pre-line;overflow-wrap:anywhere;max-width:49rem}
        .steps li::before{content:counter(step);font-family:"Bricolage Grotesque Variable",system-ui,sans-serif;font-weight:800;font-size:1.875rem;line-height:1;color:var(--kf-cook-text);white-space:nowrap}
        .notes{margin-top:2.25rem;padding:1rem 1.25rem;background:var(--kf-tint);border-radius:14px}
        .notes h2{font-size:1.375rem}
        .notes p{margin-top:.5rem;white-space:pre-line;overflow-wrap:anywhere}
        .source{margin-top:1.25rem;overflow-wrap:anywhere}
        .source a{display:inline-flex;align-items:center;min-height:2.75rem}
        footer{display:flex;justify-content:center;align-items:center;gap:.625rem;padding:1.625rem 1rem;border-top:1px solid var(--kf-line);font-size:.9375rem;color:var(--kf-muted)}
        .mark{flex:none;border-radius:9px}
        .gone{max-width:36rem;margin:0 auto;padding:5rem 1rem}
        .gone p{margin-top:.75rem;color:var(--kf-muted)}
        @media(max-width:39.999rem){
        .intro{padding:1.5rem 1rem;gap:1.125rem}
        .book{width:7.25rem}
        .cookbook-head h1{font-size:2rem;line-height:1.12;letter-spacing:-.025em}
        .cookbook-head h1.long{font-size:1.625rem}
        .lede{margin-top:.5rem;font-size:1rem}
        .count{margin-top:.375rem;font-size:.9375rem}
        .long-description{display:grid;grid-template-columns:7.25rem minmax(0,1fr);row-gap:0}
        .long-description .words{display:contents}
        .long-description .book{grid-row:1/3;grid-column:1}
        .long-description h1{grid-row:1;grid-column:2;align-self:end}
        .long-description .count{grid-row:2;grid-column:2;align-self:start}
        .long-description .lede{grid-row:3;grid-column:1/-1;margin-top:1rem}
        .body{padding:1.375rem 1rem 1.75rem;gap:1.625rem}
        .part{font-size:1.375rem;margin-bottom:.625rem}
        .grid{display:block}
        .grid li{border-top:1px solid var(--kf-line)}
        .grid a{display:flex;align-items:center;gap:.8125rem;min-height:5rem;padding:.5rem 0}
        .grid a:focus-visible{outline-offset:-3px}
        .thumb{flex:none;width:4.5rem;height:3.625rem;border-radius:9px}
        .card-words{margin-top:0}
        .grid h2,.grid h3{font-size:1.125rem}
        .time{margin-top:.1875rem}
        }
        @media(min-width:48rem){
        .recipe-head{grid-template-columns:minmax(0,1fr) minmax(0,1fr);min-height:clamp(25rem,31.25vw,36rem)}
        .recipe-words{display:flex;flex-direction:column;justify-content:center;padding:0}
        .recipe-words>div{width:100%;max-width:40rem;margin-left:auto;padding:1.875rem 1.75rem 2.125rem 2.5rem}
        .recipe-head h1{margin-top:.5rem;font-size:3.125rem;line-height:1}
        .recipe-head h1.long{font-size:2.25rem}
        .hero{order:0;aspect-ratio:auto;max-height:none}
        .recipe-body{padding:2.25rem 2.5rem 3rem}
        .cols{grid-template-columns:clamp(18.75rem,33.4%,25rem) minmax(0,1fr)}
        }
        """;

    public static string Css { get; } =
        BuildFontFace("Inter Variable", "100 900", PublicFonts.Body)
        + BuildFontFace("Bricolage Grotesque Variable", "200 800", PublicFonts.Heading)
        + Rules;

    public static string Hash { get; } =
        "sha256-" + Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(Css)));

    public static string ContentSecurityPolicy { get; } =
        $"default-src 'none'; img-src 'self'; font-src 'self'; style-src '{Hash}'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'";

    private static string BuildFontFace(string family, string weights, string file) =>
        $$"""
        @font-face{font-family:"{{family}}";font-style:normal;font-display:swap;font-weight:{{weights}};src:url({{PublicFonts.BuildAddress(
            file
        )}}) format("woff2-variations");unicode-range:U+0000-00FF,U+0131,U+0152-0153,U+02BB-02BC,U+02C6,U+02DA,U+02DC,U+0304,U+0308,U+0329,U+2000-206F,U+20AC,U+2122,U+2191,U+2193,U+2212,U+2215,U+FEFF,U+FFFD}

        """;
}
