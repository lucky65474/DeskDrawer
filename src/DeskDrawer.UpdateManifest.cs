// v288-update: parsed latest.json manifest.
using System.Collections.Generic;

sealed class UpdateManifest
{
    public string Version;
    public List<string> SetupUrls;
    public string Sha256;
    public long Size;
    public string Notes;
    public string PublishedAt;
    public string PageUrl;

    public UpdateManifest()
    {
        SetupUrls = new List<string>();
        Version = "";
        Sha256 = "";
        Notes = "";
        PublishedAt = "";
        PageUrl = "";
    }
}
