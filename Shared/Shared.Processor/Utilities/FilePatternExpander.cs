namespace Shared.Processor.Utilities;

/// <summary>
/// Utility for expanding file search patterns with brace expansion support
/// Converts patterns like "*.{zip,rar,7z}" into multiple patterns ["*.zip", "*.rar", "*.7z"]
/// </summary>
public static class FilePatternExpander
{
    /// <summary>
    /// Expands a search pattern with brace expansion into multiple patterns
    /// </summary>
    /// <param name="pattern">Pattern like "*.{zip,rar,7z}" or "*.*"</param>
    /// <returns>Array of expanded patterns</returns>
    public static string[] ExpandPattern(string pattern)
    {
        if (string.IsNullOrWhiteSpace(pattern))
        {
            return new[] { "*.*" };
        }

        // Check if pattern contains brace expansion
        if (!pattern.Contains("{") || !pattern.Contains("}"))
        {
            return new[] { pattern };
        }

        try
        {
            return ExpandBracePattern(pattern);
        }
        catch (Exception)
        {
            // If expansion fails, return original pattern
            return new[] { pattern };
        }
    }

    /// <summary>
    /// Enumerates files using expanded patterns
    /// </summary>
    /// <param name="directoryPath">Directory to search</param>
    /// <param name="searchPattern">Pattern with potential brace expansion</param>
    /// <param name="searchOption">Search option (default: TopDirectoryOnly)</param>
    /// <returns>Enumerable of file paths</returns>
    public static IEnumerable<string> EnumerateFiles(string directoryPath, string searchPattern, SearchOption searchOption = SearchOption.TopDirectoryOnly)
    {
        if (!Directory.Exists(directoryPath))
        {
            return Enumerable.Empty<string>();
        }

        var expandedPatterns = ExpandPattern(searchPattern);
        
        // Use SelectMany to flatten results from multiple patterns
        return expandedPatterns
            .SelectMany(pattern => Directory.EnumerateFiles(directoryPath, pattern, searchOption))
            .Distinct(); // Remove duplicates in case patterns overlap
    }

    /// <summary>
    /// Gets file count using expanded patterns
    /// </summary>
    /// <param name="directoryPath">Directory to search</param>
    /// <param name="searchPattern">Pattern with potential brace expansion</param>
    /// <param name="searchOption">Search option (default: TopDirectoryOnly)</param>
    /// <returns>Total count of matching files</returns>
    public static int GetFileCount(string directoryPath, string searchPattern, SearchOption searchOption = SearchOption.TopDirectoryOnly)
    {
        return EnumerateFiles(directoryPath, searchPattern, searchOption).Count();
    }

    /// <summary>
    /// Checks if a pattern contains brace expansion
    /// </summary>
    /// <param name="pattern">Pattern to check</param>
    /// <returns>True if pattern contains brace expansion</returns>
    public static bool HasBraceExpansion(string pattern)
    {
        return !string.IsNullOrWhiteSpace(pattern) && 
               pattern.Contains("{") && 
               pattern.Contains("}");
    }

    /// <summary>
    /// Gets the file extensions from a pattern
    /// </summary>
    /// <param name="pattern">Pattern like "*.{zip,rar,7z}" or "*.txt"</param>
    /// <returns>Array of extensions including the dot (e.g., [".zip", ".rar", ".7z"])</returns>
    public static string[] GetExtensions(string pattern)
    {
        var expandedPatterns = ExpandPattern(pattern);
        return expandedPatterns
            .Where(p => p.StartsWith("*."))
            .Select(p => p.Substring(1)) // Remove the "*"
            .Where(ext => !string.IsNullOrWhiteSpace(ext))
            .Distinct()
            .ToArray();
    }

    /// <summary>
    /// Internal method to expand brace patterns
    /// </summary>
    private static string[] ExpandBracePattern(string pattern)
    {
        // Find the brace section
        var braceStart = pattern.IndexOf('{');
        var braceEnd = pattern.IndexOf('}', braceStart);

        if (braceStart == -1 || braceEnd == -1 || braceEnd <= braceStart)
        {
            return new[] { pattern };
        }

        // Extract parts
        var prefix = pattern.Substring(0, braceStart);
        var suffix = pattern.Substring(braceEnd + 1);
        var braceContent = pattern.Substring(braceStart + 1, braceEnd - braceStart - 1);

        // Split by comma and create patterns
        var extensions = braceContent.Split(',', StringSplitOptions.RemoveEmptyEntries);
        var expandedPatterns = new List<string>();

        foreach (var extension in extensions)
        {
            var trimmedExtension = extension.Trim();
            if (!string.IsNullOrWhiteSpace(trimmedExtension))
            {
                expandedPatterns.Add(prefix + trimmedExtension + suffix);
            }
        }

        return expandedPatterns.Count > 0 ? expandedPatterns.ToArray() : new[] { pattern };
    }

    /// <summary>
    /// Validates if a pattern is syntactically correct
    /// </summary>
    /// <param name="pattern">Pattern to validate</param>
    /// <returns>True if pattern is valid</returns>
    public static bool IsValidPattern(string pattern)
    {
        if (string.IsNullOrWhiteSpace(pattern))
        {
            return false;
        }

        try
        {
            // Try to expand the pattern
            var expanded = ExpandPattern(pattern);
            
            // Check if all expanded patterns are valid file patterns
            foreach (var expandedPattern in expanded)
            {
                if (string.IsNullOrWhiteSpace(expandedPattern))
                {
                    return false;
                }

                // Check for invalid characters in file patterns
                var invalidChars = Path.GetInvalidFileNameChars()
                    .Where(c => c != '*' && c != '?') // Allow wildcards
                    .ToArray();

                if (expandedPattern.IndexOfAny(invalidChars) >= 0)
                {
                    return false;
                }
            }

            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Creates a human-readable description of the pattern
    /// </summary>
    /// <param name="pattern">Pattern to describe</param>
    /// <returns>Human-readable description</returns>
    public static string GetPatternDescription(string pattern)
    {
        if (string.IsNullOrWhiteSpace(pattern))
        {
            return "All files";
        }

        if (!HasBraceExpansion(pattern))
        {
            return $"Files matching: {pattern}";
        }

        var expandedPatterns = ExpandPattern(pattern);
        if (expandedPatterns.Length <= 3)
        {
            return $"Files matching: {string.Join(", ", expandedPatterns)}";
        }
        else
        {
            return $"Files matching: {string.Join(", ", expandedPatterns.Take(3))} and {expandedPatterns.Length - 3} more patterns";
        }
    }
}
