using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using SpaceLens.App.Domain.Models;

namespace SpaceLens.App.Infrastructure.Persistence;

public class ExportService
{
    public string ExportToJson(ExportReportData report, bool redactUserPaths = false)
    {
        if (redactUserPaths)
        {
            report = RedactReport(report);
        }

        var options = new JsonSerializerOptions { WriteIndented = true };
        return JsonSerializer.Serialize(report, options);
    }

    public string ExportToCsv(ExportReportData report, bool redactUserPaths = false)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Type,Name,Path,Size (Bytes),Formatted Size,Category,Last Modified");

        foreach (var file in report.TopLargestFiles)
        {
            var p = redactUserPaths ? RedactPath(file.Path) : file.Path;
            var name = EscapeCsv(file.Name);
            sb.AppendLine($"File,\"{name}\",\"{EscapeCsv(p)}\",{file.LogicalSize},\"{file.FormattedSize}\",\"{file.CategoryName}\",\"{file.FormattedLastModified}\"");
        }

        foreach (var app in report.InstalledApps)
        {
            var p = redactUserPaths ? RedactPath(app.InstallLocation) : app.InstallLocation;
            var name = EscapeCsv(app.DisplayName);
            sb.AppendLine($"App,\"{name}\",\"{EscapeCsv(p)}\",{app.EstimatedSize},\"{app.FormattedSize}\",\"Application\",\"{app.DisplayVersion}\"");
        }

        return sb.ToString();
    }

    public string ExportToHtml(ExportReportData report, bool redactUserPaths = false)
    {
        if (redactUserPaths)
        {
            report = RedactReport(report);
        }

        var sb = new StringBuilder();
        sb.AppendLine("<!DOCTYPE html>");
        sb.AppendLine("<html lang=\"en\">");
        sb.AppendLine("<head>");
        sb.AppendLine("  <meta charset=\"UTF-8\">");
        sb.AppendLine("  <title>SpaceLens Storage Intelligence Report</title>");
        sb.AppendLine("  <style>");
        sb.AppendLine("    body { font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, Helvetica, Arial, sans-serif; background: #0b0f19; color: #f8fafc; margin: 0; padding: 32px; }");
        sb.AppendLine("    .container { max-width: 1100px; margin: 0 auto; }");
        sb.AppendLine("    .header { border-bottom: 1px solid #1e293b; padding-bottom: 20px; margin-bottom: 24px; display: flex; justify-content: space-between; align-items: center; }");
        sb.AppendLine("    .logo { font-size: 24px; font-weight: bold; color: #38bdf8; display: flex; align-items: center; gap: 8px; }");
        sb.AppendLine("    .meta { color: #94a3b8; font-size: 13px; }");
        sb.AppendLine("    .kpi-grid { display: grid; grid-template-columns: repeat(4, 1fr); gap: 16px; margin-bottom: 32px; }");
        sb.AppendLine("    .card { background: #1e293b; border: 1px solid #334155; border-radius: 8px; padding: 20px; }");
        sb.AppendLine("    .card-title { color: #94a3b8; font-size: 11px; font-weight: bold; text-transform: uppercase; margin-bottom: 6px; }");
        sb.AppendLine("    .card-val { font-size: 24px; font-weight: bold; color: #38bdf8; }");
        sb.AppendLine("    h2 { font-size: 18px; margin-top: 32px; margin-bottom: 16px; color: #f8fafc; }");
        sb.AppendLine("    table { width: 100%; border-collapse: collapse; background: #131c2e; border: 1px solid #334155; border-radius: 8px; overflow: hidden; margin-bottom: 24px; }");
        sb.AppendLine("    th { background: #1e293b; padding: 12px 16px; text-align: left; font-size: 11px; color: #94a3b8; text-transform: uppercase; border-bottom: 1px solid #334155; }");
        sb.AppendLine("    td { padding: 10px 16px; border-bottom: 1px solid #1e293b; font-size: 13px; color: #e2e8f0; }");
        sb.AppendLine("    tr:last-child td { border-bottom: none; }");
        sb.AppendLine("    .badge { display: inline-block; padding: 3px 8px; border-radius: 4px; font-size: 11px; font-weight: bold; background: #334155; color: #f8fafc; }");
        sb.AppendLine("    .bar-wrap { background: #1e293b; border-radius: 4px; height: 8px; overflow: hidden; width: 100%; margin-top: 4px; }");
        sb.AppendLine("    .bar-fill { height: 100%; background: #3b82f6; }");
        sb.AppendLine("  </style>");
        sb.AppendLine("</head>");
        sb.AppendLine("<body>");
        sb.AppendLine("<div class=\"container\">");
        sb.AppendLine("  <div class=\"header\">");
        sb.AppendLine("    <div class=\"logo\">⚡ SpaceLens Storage Report</div>");
        sb.AppendLine($"    <div class=\"meta\">Generated on {report.GeneratedAt} | Target: <code>{EscapeHtml(report.TargetPath)}</code></div>");
        sb.AppendLine("  </div>");

        sb.AppendLine("  <div class=\"kpi-grid\">");
        sb.AppendLine($"    <div class=\"card\"><div class=\"card-title\">Total Size</div><div class=\"card-val\">{report.FormattedTotalSize}</div></div>");
        sb.AppendLine($"    <div class=\"card\"><div class=\"card-title\">Files Scanned</div><div class=\"card-val\">{report.FileCount:N0}</div></div>");
        sb.AppendLine($"    <div class=\"card\"><div class=\"card-title\">Duplicate Groups</div><div class=\"card-val\">{report.DuplicateGroupCount:N0}</div></div>");
        sb.AppendLine($"    <div class=\"card\"><div class=\"card-title\">Installed Apps</div><div class=\"card-val\">{report.InstalledApps.Count:N0}</div></div>");
        sb.AppendLine("  </div>");

        sb.AppendLine("  <h2>Storage Distribution by Category</h2>");
        sb.AppendLine("  <table>");
        sb.AppendLine("    <tr><th>Category</th><th>Size</th><th>Files</th><th>Share</th></tr>");
        foreach (var cat in report.Categories)
        {
            sb.AppendLine("    <tr>");
            sb.AppendLine($"      <td>{cat.Icon} {cat.Name}</td>");
            sb.AppendLine($"      <td><strong>{cat.FormattedSize}</strong></td>");
            sb.AppendLine($"      <td>{cat.FileCount:N0}</td>");
            sb.AppendLine($"      <td>{cat.PercentageOfTotal}% <div class=\"bar-wrap\"><div class=\"bar-fill\" style=\"width:{cat.PercentageOfTotal}%; background:{cat.HexColor};\"></div></div></td>");
            sb.AppendLine("    </tr>");
        }
        sb.AppendLine("  </table>");

        sb.AppendLine("  <h2>Largest Ranked Files</h2>");
        sb.AppendLine("  <table>");
        sb.AppendLine("    <tr><th>File Name</th><th>Category</th><th>Size</th><th>Last Modified</th><th>Path</th></tr>");
        foreach (var file in report.TopLargestFiles.GetRange(0, Math.Min(15, report.TopLargestFiles.Count)))
        {
            sb.AppendLine("    <tr>");
            sb.AppendLine($"      <td><strong>{EscapeHtml(file.Name)}</strong></td>");
            sb.AppendLine($"      <td><span class=\"badge\" style=\"background:{file.CategoryHexColor}22; color:{file.CategoryHexColor};\">{file.CategoryName}</span></td>");
            sb.AppendLine($"      <td>{file.FormattedSize}</td>");
            sb.AppendLine($"      <td>{file.FormattedLastModified}</td>");
            sb.AppendLine($"      <td><small style=\"color:#94a3b8;\">{EscapeHtml(file.Path)}</small></td>");
            sb.AppendLine("    </tr>");
        }
        sb.AppendLine("  </table>");

        sb.AppendLine("  <h2>Installed Applications</h2>");
        sb.AppendLine("  <table>");
        sb.AppendLine("    <tr><th>Application Name</th><th>Publisher</th><th>Version</th><th>Estimated Size</th></tr>");
        foreach (var app in report.InstalledApps.GetRange(0, Math.Min(20, report.InstalledApps.Count)))
        {
            sb.AppendLine("    <tr>");
            sb.AppendLine($"      <td><strong>{EscapeHtml(app.DisplayName)}</strong></td>");
            sb.AppendLine($"      <td>{EscapeHtml(app.Publisher)}</td>");
            sb.AppendLine($"      <td>{EscapeHtml(app.DisplayVersion)}</td>");
            sb.AppendLine($"      <td>{app.FormattedSize}</td>");
            sb.AppendLine("    </tr>");
        }
        sb.AppendLine("  </table>");

        sb.AppendLine("</div>");
        sb.AppendLine("</body>");
        sb.AppendLine("</html>");

        return sb.ToString();
    }

    private static ExportReportData RedactReport(ExportReportData src)
    {
        var copy = new ExportReportData
        {
            GeneratedAt = src.GeneratedAt,
            TargetPath = RedactPath(src.TargetPath),
            FormattedTotalSize = src.FormattedTotalSize,
            TotalBytes = src.TotalBytes,
            FileCount = src.FileCount,
            FolderCount = src.FolderCount,
            DuplicateGroupCount = src.DuplicateGroupCount,
            Categories = src.Categories,
            InstalledApps = src.InstalledApps,
            CleanupRecommendations = src.CleanupRecommendations
        };

        foreach (var f in src.TopLargestFiles)
        {
            copy.TopLargestFiles.Add(new Domain.Entities.FileRecord
            {
                Name = f.Name,
                Path = RedactPath(f.Path),
                LogicalSize = f.LogicalSize,
                Extension = f.Extension,
                Category = f.Category,
                LastModified = f.LastModified
            });
        }

        return copy;
    }

    private static string RedactPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return string.Empty;
        var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!string.IsNullOrEmpty(userProfile) && path.StartsWith(userProfile, StringComparison.OrdinalIgnoreCase))
        {
            return "%USERPROFILE%" + path.Substring(userProfile.Length);
        }
        return path;
    }

    private static string EscapeHtml(string? text) => System.Net.WebUtility.HtmlEncode(text ?? string.Empty);
    private static string EscapeCsv(string? text) => (text ?? string.Empty).Replace("\"", "\"\"");
}
