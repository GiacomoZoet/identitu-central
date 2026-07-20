namespace Identitu.Central.Services;

public static class SearchQuery
{
    // Splits a free-text query into lowercased terms. Each term is matched
    // independently so a "name surname" query spans columns. Blank => no terms.
    public static string[] Terms(string? q) =>
        string.IsNullOrWhiteSpace(q)
            ? Array.Empty<string>()
            : q.Trim().ToLower().Split(' ', StringSplitOptions.RemoveEmptyEntries);
}
