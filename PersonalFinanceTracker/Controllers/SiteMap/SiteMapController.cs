using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Text;


[AllowAnonymous]
public class SitemapController : Controller
{

    [Route("sitemap.xml")]
    public IActionResult Index()
    {

        var host = $"{Request.Scheme}://{Request.Host}";
        var sb = new StringBuilder();

        sb.AppendLine("<?xml version=\"1.0\" encoding=\"utf-8\"?>");
        sb.AppendLine("<urlset xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\">");

        // 1. Add your static pages (Home, Privacy, etc.)
        sb.AppendLine("  <url>");
        sb.AppendLine($"    <loc>{host}/</loc>");
        sb.AppendLine($"    <lastmod>{DateTime.UtcNow:yyyy-MM-dd}</lastmod>");
        sb.AppendLine("    <changefreq>daily</changefreq>");
        sb.AppendLine("    <priority>1.0</priority>");
        sb.AppendLine("  </url>");

        sb.AppendLine("  <url>");
        sb.AppendLine($"    <loc>{host}/Home/Privacy</loc>");
        sb.AppendLine($"    <lastmod>{DateTime.UtcNow:yyyy-MM-dd}</lastmod>");
        sb.AppendLine("    <changefreq>monthly</changefreq>");
        sb.AppendLine("    <priority>0.3</priority>");
        sb.AppendLine("  </url>");

        // (Optional) If you have dynamic pages from a database, loop through them here:
        // foreach(var item in yourDatabaseContext.Items)
        // {
        //     sb.AppendLine("  <url>");
        //     sb.AppendLine($"    <loc>{host}/Item/Details/{item.Id}</loc>");
        //     sb.AppendLine($"    <lastmod>{item.UpdatedAt:yyyy-MM-dd}</lastmod>");
        //     sb.AppendLine("    <changefreq>weekly</changefreq>");
        //     sb.AppendLine("    <priority>0.7</priority>");
        //     sb.AppendLine("  </url>");
        // }

        sb.AppendLine("</urlset>");

        return Content(sb.ToString(), "application/xml", Encoding.UTF8);

    }
    
}