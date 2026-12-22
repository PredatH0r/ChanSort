using System;
using System.Globalization;
using System.Threading;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using DevExpress.XtraBars;
using DevExpress.XtraEditors;

namespace ChanSort.Ui
{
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
      // for .NET Framework 4.8 simulate the same native DLL lookup that's built into modern .NET runtimes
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

      var path = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Runtimes", osAndPlatform, "native");
      if (System.IO.Directory.Exists(path))
      {
        Win32.SetDefaultDllDirectories(Win32.LOAD_LIBRARY_SEARCH_DEFAULT_DIRS);
        Win32.AddDllDirectory(path);
      }
    }
  }
}
