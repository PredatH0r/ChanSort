using ChanSort.Api;

namespace ChanSort.Loader.Vantage
{
  internal class Channel : ChannelInfo
  {
    /// <summary>
    /// name as decoded from the file, used to leave the name bytes untouched when the name was not edited
    /// </summary>
    public string OriginalName { get; set; }

    public Channel(SignalSource source, int index, int oldProgNr, string name) : base(source, index, oldProgNr, name)
    {
      this.OriginalName = name;
    }
  }
}
