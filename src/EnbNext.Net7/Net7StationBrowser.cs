namespace EnbNext.Net7;

public static class Net7StationBrowser
{
    public static Uri AppendQuery(Uri address, string query)
    {
        if (string.IsNullOrEmpty(query) || address.Query.Contains(query, StringComparison.Ordinal)) return address;
        return new UriBuilder(address) { Query = address.Query.Length == 0 ? query : address.Query[1..] + "&" + query }.Uri;
    }
}
