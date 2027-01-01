// v288-update: pure-logic self tests (no network, no real installation).
using System;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Media.Imaging;

static partial class SelfTest
{
    static bool UpdateManifestRejects(string json)
    {
        try { UpdateService.ParseManifest(json); return false; }
        catch (FormatException) { return true; }
        catch (ArgumentException) { return true; }
    }

    static void Check0(string name, bool cond)
    {
        Check(name, cond, "");
    }

    internal static void UpdateTests(string tmp)
    {
        int[] p1 = UpdateUtil.ParseVersionParts("v1.1.8");
        Check0("update parse version", p1 != null && p1.Length == 3 && p1[0] == 1 && p1[1] == 1 && p1[2] == 8);
        int[] p2 = UpdateUtil.ParseVersionParts(" 1.2.3.4-beta+meta ");
        Check0("update parse version suffix", p2 != null && p2.Length == 4 && p2[3] == 4);
        Check0("update parse version invalid", UpdateUtil.ParseVersionParts(null) == null && UpdateUtil.ParseVersionParts("") == null && UpdateUtil.ParseVersionParts("v") == null && UpdateUtil.ParseVersionParts("1..2") == null);
        Check0("update parse version reject", UpdateUtil.ParseVersionParts("1.2.3.4.5") == null && UpdateUtil.ParseVersionParts("1.2.x") == null && UpdateUtil.ParseVersionParts("1.-2") == null && UpdateUtil.ParseVersionParts("1.2.") == null);
        Check0("update compare versions", UpdateUtil.CompareVersions("1.1.8", "1.1.7") > 0 && UpdateUtil.CompareVersions("1.1.7", "v1.1.7.0") == 0 && UpdateUtil.CompareVersions("v1.1.6", "1.1.7") < 0);
        Check0("update compare 4 parts", UpdateUtil.CompareVersions("1.1.7.1", "1.1.7") > 0 && UpdateUtil.CompareVersions("1.1.7.0", "1.1.7") == 0 && UpdateUtil.CompareVersions(null, "1.0") < 0);
        Check0("update is newer", UpdateUtil.IsNewer("1.1.8", "1.1.7") && !UpdateUtil.IsNewer("1.1.7", "1.1.7") && !UpdateUtil.IsNewer("1.1.6", "1.1.7"));
        string cur = UpdateService.CurrentVersion();
        string selfVer = UpdateUtil.FileVersionOf(typeof(SelfTest).Assembly.Location);
        Check0("update current version", UpdateUtil.ParseVersionParts(cur) != null && UpdateUtil.CompareVersions(cur, selfVer) == 0);
        Check0("update format bytes", UpdateUtil.FormatBytes(512) == "512 B" && UpdateUtil.FormatBytes(1536) == "1.5 KB" && UpdateUtil.FormatBytes(1048576) == "1 MB" && UpdateUtil.FormatBytes(5767168) == "5.5 MB" && UpdateUtil.FormatBytes(-1) == "—");
        Directory.CreateDirectory(tmp);
        string hf = Path.Combine(tmp, "update-hash.txt");
        File.WriteAllText(hf, "abc", new UTF8Encoding(false));
        Check0("update sha256", UpdateUtil.Sha256Hex(hf) == "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad");
        Check0("update file version missing", UpdateUtil.FileVersionOf(Path.Combine(tmp, "nope.exe")) == null && UpdateUtil.FileVersionOf("") == null);
        Check0("update setting default", new Settings().UpdateAutoCheck);

        string sha = "BA7816BF8F01CFEA414140DE5DAE2223B00361A396177A9CB410FF61F20015AD";
        string good = "{\"version\":\"v1.1.8\",\"sha256\":\"" + sha + "\",\"setup\":[\"https://example.com/a.exe\",\"http://example.com/b.exe\"],\"size\":123456,\"notes\":\"fix\",\"publishedAt\":\"2027-01-01T00:00:00Z\",\"page\":\"https://example.com/releases\"}";
        UpdateManifest m = UpdateService.ParseManifest(good);
        Check0("update manifest array", m != null && m.Version == "v1.1.8" && m.Sha256 == sha.ToLowerInvariant() && m.SetupUrls.Count == 2 && m.SetupUrls[0] == "https://example.com/a.exe" && m.Size == 123456 && m.Notes == "fix" && m.PublishedAt == "2027-01-01T00:00:00Z" && m.PageUrl == "https://example.com/releases");
        string single = "{\"version\":\"1.1.8\",\"sha256\":\"" + sha + "\",\"setupUrl\":\"https://example.com/setup.exe\"}";
        UpdateManifest m2 = UpdateService.ParseManifest(single);
        Check0("update manifest single", m2 != null && m2.SetupUrls.Count == 1 && m2.SetupUrls[0] == "https://example.com/setup.exe" && m2.Size == 0 && m2.Notes == "" && m2.PageUrl == "");
        string page2 = "{\"version\":\"1.1.8\",\"sha256\":\"" + sha + "\",\"setup\":\"https://example.com/a.exe\",\"pageUrl\":\"https://example.com/\"}";
        Check0("update manifest pageUrl", UpdateService.ParseManifest(page2).PageUrl == "https://example.com/");
        Check0("update manifest reject empty", UpdateManifestRejects("") && UpdateManifestRejects("[]") && UpdateManifestRejects("{}"));
        Check0("update manifest reject version", UpdateManifestRejects("{\"version\":\"1.x\",\"sha256\":\"" + sha + "\",\"setup\":\"https://e.com/a\"}"));
        Check0("update manifest reject sha", UpdateManifestRejects("{\"version\":\"1.1.8\",\"sha256\":\"abc\",\"setup\":\"https://e.com/a\"}") && UpdateManifestRejects("{\"version\":\"1.1.8\",\"sha256\":\"" + sha.Substring(1) + "z\",\"setup\":\"https://e.com/a\"}"));
        Check0("update manifest reject setup", UpdateManifestRejects("{\"version\":\"1.1.8\",\"sha256\":\"" + sha + "\",\"setup\":\"ftp://e.com/a\"}") && UpdateManifestRejects("{\"version\":\"1.1.8\",\"sha256\":\"" + sha + "\",\"setup\":\"/rel/a.exe\"}"));
        Check0("update manifest reject array", UpdateManifestRejects("{\"version\":\"1.1.8\",\"sha256\":\"" + sha + "\",\"setup\":[]}") && UpdateManifestRejects("{\"version\":\"1.1.8\",\"sha256\":\"" + sha + "\",\"setup\":[\"https://e.com/a\",5]}"));
        Check0("update manifest reject size", UpdateManifestRejects("{\"version\":\"1.1.8\",\"sha256\":\"" + sha + "\",\"setup\":\"https://e.com/a\",\"size\":0}") && UpdateManifestRejects("{\"version\":\"1.1.8\",\"sha256\":\"" + sha + "\",\"setup\":\"https://e.com/a\",\"size\":\"5\"}"));
        Check0("update manifest reject fields", UpdateManifestRejects("{\"version\":\"1.1.8\",\"sha256\":\"" + sha + "\",\"setup\":\"https://e.com/a\",\"notes\":5}") && UpdateManifestRejects("{\"version\":\"1.1.8\",\"sha256\":\"" + sha + "\",\"setup\":\"https://e.com/a\",\"page\":\"ftp://e.com\"}"));
        Check0("update manifest reject trailing", UpdateManifestRejects(good + "x"));

        string args = UpdateApplier.BuildApplyArguments("C:\\Temp\\a b\\DeskDrawer-Setup-1.1.8.exe", "abc123", "1.1.8", "C:\\Program Files\\DeskDrawer", 4321);
        Check0("update apply args", args == "--apply-update \"C:\\Temp\\a b\\DeskDrawer-Setup-1.1.8.exe\" \"abc123\" \"1.1.8\" \"C:\\Program Files\\DeskDrawer\" 4321");
        string quoted = UpdateApplier.QuoteArg("C:\\a\"b\\");
        string quoteExpect = "\"C:\\a" + new string('\\', 1) + "\"b" + new string('\\', 2) + "\"";
        Check0("update apply args quote", quoted == quoteExpect && UpdateApplier.QuoteArg(null) == "\"\"");
        Check0("update apply flag", UpdateApplier.IndexOfFlag(new string[] { "x", "--apply-update", "a" }) == 1 && UpdateApplier.IndexOfFlag(new string[] { "x" }) < 0 && UpdateApplier.IndexOfFlag(null) < 0);
        Check0("update apply flag case", UpdateApplier.IndexOfFlag(new string[] { "--APPLY-UPDATE" }) == 0);
        Check0("update same version install ok", UpdateUtil.CompareVersions(selfVer, cur) >= 0);

        bool sponsorStreams = false;
        using (Stream sal = Assembly.GetExecutingAssembly().GetManifestResourceStream("DeskDrawer.sponsor.alipay.png"))
        using (Stream swe = Assembly.GetExecutingAssembly().GetManifestResourceStream("DeskDrawer.sponsor.wechat.png"))
            sponsorStreams = sal != null && sal.Length > 0 && swe != null && swe.Length > 0;
        Check0("sponsor qr streams", sponsorStreams);
        BitmapSource qa = SettingsCenterController.LoadSponsorQr("DeskDrawer.sponsor.alipay.png");
        BitmapSource qw = SettingsCenterController.LoadSponsorQr("DeskDrawer.sponsor.wechat.png");
        Check0("sponsor qr names", SettingsCenterController.SponsorQrResourceNames.Length == 2
            && SettingsCenterController.SponsorResourceExists("DeskDrawer.sponsor.alipay.png")
            && SettingsCenterController.SponsorResourceExists("DeskDrawer.sponsor.wechat.png")
            && qa != null && qa.PixelWidth == 520 && qa.PixelHeight == 520
            && qw != null && qw.PixelWidth == 520 && qw.PixelHeight == 520);
    }
}
