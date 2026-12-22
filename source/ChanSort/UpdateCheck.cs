using System;
#if NETFRAMEWORK
using System.Net;
#else
using System.Net.Http;
#endif
using System.Text.RegularExpressions;
using System.Threading;
using ChanSort.Ui.Properties;
using DevExpress.XtraEditors;

namespace ChanSort.Ui;

class UpdateCheck
{
  private const string UpdateUrl = "https://api.github.com/repos/PredatH0r/ChanSort/releases?per_page=1";
  private const string SearchString = "\"tag_name\"";

  public static void CheckForNewVersion()
  {
    var check = new UpdateCheck();
    Thread thread = new Thread(check.Check);
    thread.Start();
  }

  private void Check()
  {
    try
    {
      var newVersion = this.GetLatestVersion();
      if (string.Compare(newVersion, MainForm.AppVersionFull.TrimStart('v'), StringComparison.InvariantCulture) > 0)
        this.NotifyAboutNewVersion(newVersion);
    }
    catch { /* Ignore errors */ }
  }

  private string GetLatestVersion()
  {
#if NETFRAMEWORK
    using WebClient client = new WebClient();
    client.Proxy = null; // prevent a 1min wait/timeout by a .NET bug
    client.Headers["Accept"] = "application/vnd.github+json";
    client.Headers["User-Agent"] = "ChanSort";
    var response = client.DownloadString(UpdateUrl);
#else
    using var client = new HttpClient();
    client.DefaultRequestHeaders.Add("Accept", "application/vnd.github+json");
    client.DefaultRequestHeaders.Add("User-Agent", "ChanSort");
    var response = client.GetStringAsync(UpdateUrl).GetAwaiter().GetResult();
#endif

    int start = response.IndexOf(SearchString, StringComparison.InvariantCulture);
    if (start >= 0)
    {
      var match = Regex.Match(response.Substring(start), @"\s*:\s*\""v([^\""]+)");
      if (match.Success)
        return match.Groups[1].Value;
    }
    return string.Empty;
  }

  private void NotifyAboutNewVersion(string newVersion)
  {
    if (XtraMessageBox.Show(
          string.Format(Resources.UpdateCheck_NotifyAboutNewVersion_Message, newVersion),
          Resources.UpdateCheck_NotifyAboutNewVersion_Caption,
          System.Windows.Forms.MessageBoxButtons.YesNo,
          System.Windows.Forms.MessageBoxIcon.Question,
          System.Windows.Forms.MessageBoxDefaultButton.Button1) != System.Windows.Forms.DialogResult.Yes)
      return;
    BrowserHelper.OpenUrl(UpdateUrl);
  }
}