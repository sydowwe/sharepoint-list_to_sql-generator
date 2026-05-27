namespace SharePointToPostgresMigrator.SharePoint;

public static class SystemColumnFilter
{
    private static readonly HashSet<string> Known = new(StringComparer.OrdinalIgnoreCase)
    {
        "ContentTypeId", "ContentType", "Edit", "Item Type", "Path",
        "_UIVersionString", "_ModerationStatus", "FileLeafRef", "FileRef",
        "ID", // SP "ID" — keep mapped to legacy_sp_id manually; auto-skip when scaffolding
        "Attachments", "GUID", "WorkflowVersion", "_HasCopyDestinations",
        "_CopySource", "owshiddenversion", "_Level", "_IsCurrentVersion",
        "ItemChildCount", "FolderChildCount", "AppAuthor", "AppEditor",
        "Compliance Asset Id", "Order"
    };

    public static bool IsSystemColumn(string header)
    {
        if (string.IsNullOrWhiteSpace(header)) return true;
        if (Known.Contains(header)) return true;
        if (header.Contains("_x0020_", StringComparison.OrdinalIgnoreCase)) return true;
        if (header.StartsWith("_", StringComparison.Ordinal)) return true;
        return false;
    }
}
