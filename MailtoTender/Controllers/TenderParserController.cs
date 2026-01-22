
using AngleSharp;
using Microsoft.AspNetCore.Mvc;
using System.Globalization;

namespace TenderParserApi.Controllers;

public class Document
{
    public string title { get; set; }
    public string url { get; set; }
    public string filename { get; set; }
    public string executionLocation { get; set; }
    public string publicationType { get; set; }
    public string description { get; set; }
    public string publicationDate { get; set; }
    public string closingDate { get; set; }
    public string procedure { get; set; }
    public string assignmentType { get; set; }
}

[ApiController]
[Route("api/tender")]
public class TenderController : ControllerBase
{
    [HttpPost("parse")]
    public async Task<IActionResult> ParseHtml()
    {
        // Read raw HTML body
        using var reader = new StreamReader(Request.Body);
        string html = await reader.ReadToEndAsync();

        if (string.IsNullOrWhiteSpace(html))
            return BadRequest(new { error = "HTML body is empty" });

        var documents = await ExtractTenders(html);
        return Ok(documents);
    }

    private async Task<List<Document>> ExtractTenders(string html)
    {
        var list = new List<Document>();

        var context = BrowsingContext.New(Configuration.Default);
        var doc = await context.OpenAsync(req => req.Content(html));

        // Select all tender blocks
        var tenderBlocks = doc.QuerySelectorAll("table.lower-body-container-bold-title");

        foreach (var block in tenderBlocks)
        {
            var d = new Document();
            d.publicationDate = DateTime.Now.ToString("MMM dd, yyyy", new CultureInfo("en-US"));

            // TITLE + URL
            var link = block.QuerySelector("a");
            d.title = link?.TextContent?.Trim() ?? "";
            d.url = link?.GetAttribute("originalsrc")
                    ?? link?.GetAttribute("href")
                    ?? "";

            // FILE NAME
            d.filename = string.Join("_", d.title.Split(Path.GetInvalidFileNameChars()))
                            .Replace(" ", "_");

            // SPANS (executionLocation, publicationType, description)
            var spans = block.QuerySelectorAll("span")
                             .Select(s => s.TextContent.Trim())
                             .Where(s => !string.IsNullOrWhiteSpace(s))
                             .ToList();

            d.executionLocation = spans.ElementAtOrDefault(1) ?? "";
            d.publicationType = spans.ElementAtOrDefault(2) ?? "";
            d.description = spans.ElementAtOrDefault(3) ?? "";

            // LABEL-BASED FIELDS
            d.closingDate = ExtractLabel(block, "Sluiting");
            d.procedure = ExtractLabel(block, "Procedure");
            d.assignmentType = ExtractLabel(block, "Type opdracht");

            list.Add(d);
        }

        return list;
    }

    private string ExtractLabel(AngleSharp.Dom.IElement block, string label)
    {
        var strong = block.QuerySelectorAll("strong")
            .FirstOrDefault(s => s.TextContent.Trim().StartsWith(label));

        if (strong == null) return "";

        var nextSpan = strong.NextElementSibling;
        return nextSpan?.TextContent?.Trim() ?? "";
    }
}
