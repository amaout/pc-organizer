using System.Text.RegularExpressions;
using PcOrganizer.Core.Models;
using PcOrganizer.Core.Platform;
using PcOrganizer.Core.Util;

namespace PcOrganizer.Core.Rules;

public sealed partial class RuleEngine
{
    /// <summary>Extensions de téléchargements en cours : jamais touchées.</summary>
    public static readonly HashSet<string> PartialExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".crdownload", ".part", ".partial", ".download", ".opdownload", ".tmp", ".!ut", ".ini", ".lnk", ".url",
    };

    private readonly IReadOnlyList<SortRule> _rules;
    private readonly IFolderResolver _folders;

    public RuleEngine(IReadOnlyList<SortRule> rules, IFolderResolver? folders = null)
    {
        _rules = rules;
        _folders = folders ?? KnownFolders.Instance;
    }

    public SortRule? Match(string filePath)
    {
        string ext = Path.GetExtension(filePath);
        if (string.IsNullOrEmpty(ext) || PartialExtensions.Contains(ext)) return null;
        return _rules.FirstOrDefault(r => r.Matches(ext));
    }

    /// <summary>Dossier cible d'un fichier, ou null si aucune règle / jeton inconnu.</summary>
    public string? ResolveTarget(string filePath, DateTime fileDate)
    {
        var rule = Match(filePath);
        return rule is null ? null : ExpandTemplate(rule.Target, fileDate);
    }

    public string? ExpandTemplate(string template, DateTime date)
    {
        bool unknown = false;
        string result = TokenRegex().Replace(template, m =>
        {
            string token = m.Groups[1].Value;
            switch (token.ToLowerInvariant())
            {
                case "année":
                case "annee":
                case "year":
                    return date.Year.ToString("0000");
                case "mois":
                case "month":
                    return date.Month.ToString("00");
            }
            string? folder = _folders.Resolve(token);
            if (folder is null) unknown = true;
            return folder ?? "";
        });
        if (unknown || string.IsNullOrWhiteSpace(result)) return null;
        return Path.GetFullPath(result);
    }

    /// <summary>Construit le plan de déplacement pour les fichiers donnés (sans rien toucher).</summary>
    public List<PlannedAction> BuildPlan(IEnumerable<string> files, Func<string, bool>? exists = null)
    {
        exists ??= File.Exists;
        var plan = new List<PlannedAction>();
        var reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var file in files)
        {
            FileInfo info;
            try
            {
                info = new FileInfo(file);
                if (!info.Exists) continue;
                if ((info.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue;
            }
            catch { continue; }

            var rule = Match(file);
            if (rule is null) continue;
            string? target = ExpandTemplate(rule.Target, info.LastWriteTime);
            if (target is null) continue;
            if (PathUtil.SameFolder(info.DirectoryName!, target)) continue;

            string wanted = Path.Combine(target, info.Name);
            bool conflict = exists(wanted) || reserved.Contains(wanted);
            string dest = PathUtil.MakeUnique(wanted, p => exists(p) || reserved.Contains(p));
            reserved.Add(dest);

            plan.Add(new PlannedAction(
                ActionKind.Move, info.FullName, dest, info.Length,
                conflict ? $"Renommé en « {Path.GetFileName(dest)} » (nom déjà pris)" : rule.Name));
        }
        return plan;
    }

    /// <summary>Fichiers de premier niveau des dossiers surveillés.</summary>
    public static IEnumerable<string> TopLevelFiles(IEnumerable<string> folders)
    {
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = false,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.Hidden | FileAttributes.System,
        };
        foreach (var folder in folders)
        {
            if (!Directory.Exists(folder)) continue;
            IEnumerable<string> files;
            try { files = Directory.EnumerateFiles(folder, "*", options).ToList(); }
            catch { continue; }
            foreach (var f in files) yield return f;
        }
    }

    [GeneratedRegex(@"\{([^{}]+)\}")]
    private static partial Regex TokenRegex();
}
