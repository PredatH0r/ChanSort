using DevExpress.XtraBars;
using DevExpress.XtraEditors;
using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace ChanSort.Ui;

static class Program
{
  internal static bool ChangeLanguage;
    
  [STAThread]
  static void Main()
  {
    // if there is no valid locale set up in the Windows region settings, SharpZipLib will fail to open zip files.
    if (Thread.CurrentThread.CurrentCulture.TextInfo.OEMCodePage <= 1)
      Thread.CurrentThread.CurrentCulture = new CultureInfo("en-US");
    if (Thread.CurrentThread.CurrentUICulture.TextInfo.OEMCodePage <= 1)
      Thread.CurrentThread.CurrentUICulture = new CultureInfo("en-US");

    AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;
    Application.ThreadException += Application_ThreadException;
    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);

    //WindowsFormsSettings.AllowDpiScale = true;
    //WindowsFormsSettings.AllowAutoScale = DefaultBoolean.True;
    WindowsFormsSettings.SetPerMonitorDpiAware();
    //WindowsFormsSettings.ForceDirectXPaint();
    WindowsFormsSettings.EnableFormSkins();
    //WindowsFormsSettings.ForcePaintApiDiagnostics(PaintApiDiagnosticsLevel.Default);
    BarAndDockingController.Default.PropertiesBar.ScaleIcons = false;
    //WindowsFormsSettings.DefaultFont = new System.Drawing.Font("Tahoma", 8.25f);
    //DevExpress.Skins.SkinManager.EnableFormSkins();

    Application.EnableVisualStyles();
    Application.SetCompatibleTextRenderingDefault(false);

    SetNativeDllDirectory();

#if !NETFRAMEWORK
    // while .NET Framework comes with built-in encodings, .NET 5+ requires a separate NuGet and this init code
    Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
#endif

    do
    {
      ChangeLanguage = false;
      Application.Run(new MainForm());
    } while (ChangeLanguage);
  }

  private static void Application_ThreadException(object sender, ThreadExceptionEventArgs e)
  {
    HandleException(e.Exception);
  }

  private static void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e)
  {
    HandleException(e.ExceptionObject as Exception);
  }

  private static void HandleException(Exception ex)
  {
    MessageBox.Show(
      "Bei der Programmausführung trat folgender Fehler auf:\n" + (ex == null ? "(null)" : ex.ToString()),
      "Fehler bei Programmausführung", MessageBoxButtons.OK, MessageBoxIcon.Error);
  }

  private static void SetNativeDllDirectory()
  {
#if NETFRAMEWORK
    // .NET 10+ automatically look for native DLLs in the Runtimes/xxx/native folder, so we have to add that folder to the DLL search path.
    // .NET Framework 4.8 doesn't have such an automatic search path and requires either modifying the DLL search path or copying the native DLLs to the same folder as the EXE.
    var osAndPlatform = "";
    switch(Environment.OSVersion.Platform)
    {
      case PlatformID.Win32NT:
        osAndPlatform = "win";
        break;
      case PlatformID.Unix:
        osAndPlatform = "linux";
        break;
      case PlatformID.MacOSX:
        osAndPlatform = "osx";
        break;
      default:
        return;
    }

    switch(RuntimeInformation.ProcessArchitecture)
    {
      case Architecture.X64:
        osAndPlatform += "-x64";
        break;
      case Architecture.Arm64:
        osAndPlatform += "-arm64";
        break;
      default:
        return;
    }

    var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Runtimes", osAndPlatform, "native");
    if (!Directory.Exists(path)) 
      return;
    
    if (osAndPlatform.StartsWith("win"))
    {
      // special handling for Windows in case the EXE is located in a write-protected folder (e.g. Program Files)
      Win32.SetDefaultDllDirectories(Win32.LOAD_LIBRARY_SEARCH_DEFAULT_DIRS);
      Win32.AddDllDirectory(path);
    }
    else
    {
      try
      {
        // copy native DLLs to the same folder as the EXE so that they can be found by the OS loader
        var destDir = Path.GetDirectoryName(Application.ExecutablePath);
        foreach (var file in Directory.GetFiles(path))
        {
          var destPath = Path.Combine(destDir, Path.GetFileName(file));
          if (!File.Exists(destPath) || File.GetLastWriteTime(file) != File.GetLastWriteTime(destPath))
            File.Copy(file, destPath); 
        }
      }
      catch (IOException ex)
      {
        XtraMessageBox.Show("Unable to copy native DLLs to application directory. The program may not work as expected:\n" + ex.Message);
      }
    }
#endif
  }

}