using ChanSort.Api;

namespace ChanSort.Loader.Vantage
{
  public class VantagePlugin : ISerializerPlugin
  {
    /*
     * Vantage DVB receivers with firmware from Intek Digital save their channel list to USB as a "Channel dd-mm-yyyy.si" file
     * (together with a "System*.sis" and "Timer*.sit" file, which are not used by ChanSort).
     * Tested with a Vantage HD 6000 S.
     */

    public string DllName { get; set; }
    public string PluginName => "Vantage / Intek Digital (*.si)";
    public string FileFilter => "*.si";

    public SerializerBase CreateSerializer(string inputFile)
    {
      return new Serializer(inputFile);
    }
  }
}
