using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ChanSort.Api;

namespace ChanSort.Loader.Vantage
{
  /*
   * This serializer reads "Channel dd-mm-yyyy.si" channel lists of Vantage DVB receivers with firmware from Intek Digital.
   * The file is a little-endian memory image with fixed-size tables at fixed offsets:
   *
   * 0x00000  char[8]        magic "INTEKDGT"
   * 0x00008  uint32         CRC-32/MPEG-2 (poly 0x04C11DB7, init 0xFFFFFFFF, MSB first, no final XOR) over 0x0000C-0xB042F
   * 0x02754                 receiver settings (not decoded)
   * 0x02950  uint16[5]      number of satellites, services, TV services, transponders, providers
   * 0x0295C  200 * 48       satellites
   * 0x04EDC  20000 * 32     services
   * 0xA12DC  9 * 820        favorite groups
   * 0xA2FB0  3000 * 16      transponders
   * 0xAEB30  400 * 16       provider names
   * 0xB0430                 zero padding and a 40 byte trailer (unknown uint32, uint32 trailer length, char[32] file name),
   *                         which are not covered by the CRC and are left untouched
   *
   * satellite (48 bytes):   uint16 index, uint16 orbital position in 1/10 degree, char[16] name, uint16 number of transponders,
   *                         LNB settings, at offset 44 the character 'E' or 'W'.
   *                         The last entries are pseudo-satellites holding the DVB-T and DVB-C transponders.
   * transponder (16 bytes): uint16 satellite index, byte polarity (0=H, 1=V), byte system/modulation (sat: 0=DVB-S, 1=DVB-S2;
   *                         cable: 2,3,4 depending on QAM), uint16 TSID, uint16 unknown, uint16 ONID, uint16 frequency in MHz,
   *                         uint16 symbol rate in kSym/s (DVB-T: bandwidth in MHz), uint16 zero
   * service (32 bytes):     uint16 SID, uint16 provider index, uint16 transponder index, uint16 video PID, uint16 audio PID,
   *                         uint16 PCR PID (0x7FFF = automatic), uint16 zero, uint16 flags (0x01 = encrypted),
   *                         char[16] zero-terminated name with optional DVB character set prefix
   * favorite group (820):   char[16] name, uint16[400] service indices, uint16 number of entries (stored twice)
   *
   * The program number of a service is not stored. It is the position of the record in the service table. All TV services come first,
   * followed by the radio services, and both are numbered individually. Favorite groups refer to services by their record index.
   * Therefore the service records are physically reordered when saving and the favorite groups are rewritten.
   */
  class Serializer : SerializerBase
  {
    private const string Magic = "INTEKDGT";
    private const int OffCrc = 0x08;
    private const int OffCrcData = 0x0C;

    private const int OffSatelliteCount = 0x2950;
    private const int OffServiceCount = 0x2952;
    private const int OffTvServiceCount = 0x2954;
    private const int OffTransponderCount = 0x2956;
    private const int OffProviderCount = 0x2958;

    private const int OffSatellites = 0x295C;
    private const int MaxSatellites = 200;
    private const int LenSatellite = 48;

    private const int OffServices = 0x4EDC;
    private const int MaxServices = 20000;
    private const int LenService = 32;
    private const int OffServiceName = 16;
    private const int LenServiceName = 16;

    private const int OffFavorites = 0xA12DC;
    private const int NumFavorites = 9;
    private const int LenFavorite = 820;
    private const int LenFavoriteName = 16;
    private const int MaxFavoriteEntries = 400;
    private const int OffFavoriteCount = LenFavoriteName + MaxFavoriteEntries * 2;

    private const int OffTransponders = 0xA2FB0;
    private const int MaxTransponders = 3000;
    private const int LenTransponder = 16;

    private const int OffProviders = 0xAEB30;
    private const int MaxProviders = 400;
    private const int LenProvider = 16;

    private const int EndOfData = 0xB0430;

    private const int PidAutomatic = 0x7FFF;

    private const SignalSource AllMedia = SignalSource.Dvb | SignalSource.Antenna | SignalSource.Cable | SignalSource.Sat;
    private readonly ChannelList tvChannels = new ChannelList(AllMedia | SignalSource.Tv, "TV");
    private readonly ChannelList radioChannels = new ChannelList(AllMedia | SignalSource.Radio, "Radio");

    private byte[] data;
    private int satelliteCount;
    private int transponderCount;
    private int providerCount;
    private int serviceCount;
    private int tvServiceCount;
    private readonly StringBuilder log = new StringBuilder();

    #region ctor()
    public Serializer(string inputFile) : base(inputFile)
    {
      this.Features.ChannelNameEdit = ChannelNameEditMode.All;
      this.Features.DeleteMode = DeleteMode.Physically;
      this.Features.CanSaveAs = true;
      this.Features.CanHaveGaps = false;
      this.Features.CanSkipChannels = false;
      this.Features.CanLockChannels = false;
      this.Features.CanHideChannels = false;
      this.Features.FavoritesMode = FavoritesMode.OrderedPerSource;
      this.Features.MaxFavoriteLists = NumFavorites;
      this.Features.AllowGapsInFavNumbers = false;
      this.Features.CanEditFavListNames = false;

      this.DataRoot.AddChannelList(this.tvChannels);
      this.DataRoot.AddChannelList(this.radioChannels);

      foreach (var list in this.DataRoot.ChannelLists)
      {
        list.VisibleColumnFieldNames.Remove(nameof(ChannelInfo.Skip));
        list.VisibleColumnFieldNames.Remove(nameof(ChannelInfo.Lock));
        list.VisibleColumnFieldNames.Remove(nameof(ChannelInfo.Hidden));
        list.VisibleColumnFieldNames.Remove(nameof(ChannelInfo.ServiceType));
        list.VisibleColumnFieldNames.Remove(nameof(ChannelInfo.ServiceTypeName));
        list.VisibleColumnFieldNames.Remove(nameof(ChannelInfo.ShortName));
      }
    }
    #endregion

    // loading

    #region Load()
    public override void Load()
    {
      var info = new FileInfo(this.FileName);
      if (info.Length < Magic.Length)
        throw LoaderException.TryNext("File is too small to be a Vantage / Intek Digital channel list");

      this.data = File.ReadAllBytes(this.FileName);
      if (Encoding.ASCII.GetString(this.data, 0, Magic.Length) != Magic)
        throw LoaderException.TryNext("File does not start with \"" + Magic + "\"");
      if (this.data.Length < EndOfData)
        throw LoaderException.Fail($"Unsupported Vantage / Intek Digital file: expected at least {EndOfData} bytes, but file has only {this.data.Length}");

      var expectedCrc = BitConverter.ToUInt32(this.data, OffCrc);
      var calculatedCrc = this.CalcChecksum();
      if (expectedCrc != calculatedCrc)
        throw LoaderException.Fail($"Invalid checksum or unsupported variant of the Vantage / Intek Digital file format: expected {expectedCrc:x8}, calculated {calculatedCrc:x8}");

      this.satelliteCount = this.ReadCount(OffSatelliteCount, MaxSatellites, "satellites");
      this.transponderCount = this.ReadCount(OffTransponderCount, MaxTransponders, "transponders");
      this.providerCount = this.ReadCount(OffProviderCount, MaxProviders, "providers");
      this.serviceCount = this.ReadCount(OffServiceCount, MaxServices, "services");
      this.tvServiceCount = this.ReadCount(OffTvServiceCount, this.serviceCount, "TV services");

      this.LoadSatellites();
      this.LoadTransponders();
      this.LoadChannels();
      this.LoadFavorites();
    }
    #endregion

    #region ReadCount()
    private int ReadCount(int offset, int max, string what)
    {
      var count = this.GetWord(offset);
      if (count > max)
        throw LoaderException.Fail($"Unsupported Vantage / Intek Digital file: number of {what} is {count}, but must not be larger than {max}");
      return count;
    }
    #endregion

    #region LoadSatellites()
    private void LoadSatellites()
    {
      for (int i = 0; i < this.satelliteCount; i++)
      {
        var off = OffSatellites + i * LenSatellite;
        var sat = new Satellite(i);
        sat.Name = this.GetString(off + 4, 16);
        var pos = this.GetWord(off + 2);
        var eastWest = this.data[off + 44] == 'W' ? "W" : "E";
        sat.OrbitalPosition = $"{pos / 10}.{pos % 10}{eastWest}";
        this.DataRoot.AddSatellite(sat);
      }
    }
    #endregion

    #region LoadTransponders()
    private void LoadTransponders()
    {
      for (int i = 0; i < this.transponderCount; i++)
      {
        var off = OffTransponders + i * LenTransponder;
        var tp = new Transponder(i);
        tp.TransportStreamId = this.GetWord(off + 4);
        tp.OriginalNetworkId = this.GetWord(off + 8);
        tp.FrequencyInMhz = this.GetWord(off + 10);

        // DVB-T and DVB-C transponders are assigned to pseudo-satellites. They are detected by their frequency (below the satellite C-band).
        // DVB-C transponders have a modulation value >= 2, DVB-T transponders have their bandwidth in MHz instead of a symbol rate.
        var modulation = this.data[off + 3];
        if (tp.FrequencyInMhz >= 1000)
        {
          tp.SignalSource = SignalSource.DvbS;
          tp.Polarity = this.data[off + 2] == 0 ? 'H' : 'V';
          tp.SymbolRate = this.GetWord(off + 12);
        }
        else if (modulation >= 2)
        {
          tp.SignalSource = SignalSource.DvbC;
          tp.SymbolRate = this.GetWord(off + 12);
        }
        else
          tp.SignalSource = SignalSource.DvbT;

        this.DataRoot.Satellites.TryGetValue(this.GetWord(off + 0), out var sat);
        this.DataRoot.AddTransponder(sat, tp);
      }
    }
    #endregion

    #region LoadChannels()
    private void LoadChannels()
    {
      var decoder = new DvbStringDecoder(this.DefaultEncoding);
      for (int i = 0; i < this.serviceCount; i++)
      {
        var off = OffServices + i * LenService;
        var isTv = i < this.tvServiceCount;
        var list = isTv ? this.tvChannels : this.radioChannels;

        this.DataRoot.Transponder.TryGetValue(this.GetWord(off + 4), out var tp);
        var source = (tp?.SignalSource ?? SignalSource.DvbS) | (isTv ? SignalSource.Tv : SignalSource.Radio);

        var chan = new Channel(source, i, isTv ? i + 1 : i - this.tvServiceCount + 1, this.DecodeName(decoder, off));
        chan.ServiceId = this.GetWord(off + 0);
        chan.VideoPid = this.GetPid(off + 6);
        chan.AudioPid = this.GetPid(off + 8);
        chan.PcrPid = this.GetPid(off + 10);
        chan.Encrypted = (this.GetWord(off + 14) & 0x0001) != 0;

        var providerIndex = this.GetWord(off + 2);
        if (providerIndex < this.providerCount)
          chan.Provider = this.GetString(OffProviders + providerIndex * LenProvider, LenProvider);

        if (tp != null)
        {
          chan.Transponder = tp;
          chan.FreqInMhz = tp.FrequencyInMhz;
          chan.SymbolRate = tp.SymbolRate;
          chan.Polarity = tp.Polarity;
          chan.OriginalNetworkId = tp.OriginalNetworkId;
          chan.TransportStreamId = tp.TransportStreamId;
          if (tp.Satellite != null && (tp.SignalSource & SignalSource.Sat) != 0)
          {
            chan.Satellite = tp.Satellite.Name;
            chan.SatPosition = tp.Satellite.OrbitalPosition;
          }
        }
        else
          this.log.AppendLine($"Service #{i} \"{chan.Name}\" refers to non-existing transponder #{this.GetWord(off + 4)}");

        this.DataRoot.AddChannel(list, chan);
      }
    }
    #endregion

    #region DecodeName()
    private string DecodeName(DvbStringDecoder decoder, int offService)
    {
      var off = offService + OffServiceName;
      var len = 0;
      while (len < LenServiceName && this.data[off + len] != 0)
        ++len;
      decoder.GetChannelNames(this.data, off, len, out var longName, out _);
      return longName;
    }
    #endregion

    #region LoadFavorites()
    private void LoadFavorites()
    {
      var channelByIndex = new Dictionary<int, ChannelInfo>();
      foreach (var list in this.DataRoot.ChannelLists)
      {
        foreach (var chan in list.Channels)
          channelByIndex[(int)chan.RecordIndex] = chan;
      }

      for (int fav = 0; fav < NumFavorites; fav++)
      {
        var off = OffFavorites + fav * LenFavorite;
        var name = this.GetString(off, LenFavoriteName);
        this.tvChannels.SetFavListCaption(fav, name);
        this.radioChannels.SetFavListCaption(fav, name);

        // TV and radio channels are numbered individually within a favorite group
        int tvPos = 0, radioPos = 0;
        var count = Math.Min((int)this.GetWord(off + OffFavoriteCount), MaxFavoriteEntries);
        for (int i = 0; i < count; i++)
        {
          var index = this.GetWord(off + LenFavoriteName + i * 2);
          if (!channelByIndex.TryGetValue(index, out var chan))
          {
            this.log.AppendLine($"Favorite group \"{name}\" refers to non-existing service #{index}");
            continue;
          }
          if (chan.GetOldPosition(1 + fav) > 0) // ignore duplicate entries
            continue;
          chan.SetOldPosition(1 + fav, index < this.tvServiceCount ? ++tvPos : ++radioPos);
        }
      }
    }
    #endregion

    #region DefaultEncoding
    public override Encoding DefaultEncoding
    {
      get => base.DefaultEncoding;
      set
      {
        base.DefaultEncoding = value;
        if (this.data == null)
          return;

        // names without a DVB character set prefix depend on the default encoding
        var decoder = new DvbStringDecoder(value);
        foreach (var list in this.DataRoot.ChannelLists)
        {
          foreach (var chan in list.Channels.OfType<Channel>())
          {
            var wasModified = chan.IsNameModified || chan.Name != chan.OriginalName;
            chan.OriginalName = this.DecodeName(decoder, OffServices + (int)chan.RecordIndex * LenService);
            if (!wasModified)
              chan.Name = chan.OriginalName;
          }
        }
      }
    }
    #endregion

    // saving

    #region Save()
    public override void Save()
    {
      if (!string.IsNullOrEmpty(this.SaveAsFileName))
        this.FileName = this.SaveAsFileName;

      var tv = GetChannelsToSave(this.tvChannels);
      var radio = GetChannelsToSave(this.radioChannels);
      var all = tv.Concat(radio).ToList();

      // physically reorder the service records: TV channels first, followed by the radio channels
      var services = new byte[all.Count * LenService];
      for (int i = 0; i < all.Count; i++)
      {
        var chan = all[i];
        var off = i * LenService;
        Array.Copy(this.data, OffServices + (int)chan.RecordIndex * LenService, services, off, LenService);
        if (chan.IsNameModified || chan.Name != chan.OriginalName)
          this.EncodeName(services, off + OffServiceName, chan.Name);
      }
      Array.Copy(services, 0, this.data, OffServices, services.Length);
      if (all.Count < this.serviceCount)
        Array.Clear(this.data, OffServices + services.Length, (this.serviceCount - all.Count) * LenService);

      for (int i = 0; i < all.Count; i++)
      {
        all[i].RecordIndex = i;
        all[i].OriginalName = all[i].Name;
      }

      this.serviceCount = all.Count;
      this.tvServiceCount = tv.Count;
      this.SetWord(OffServiceCount, this.serviceCount);
      this.SetWord(OffTvServiceCount, this.tvServiceCount);

      this.SaveFavorites(tv, radio);

      var crc = this.CalcChecksum();
      this.data[OffCrc + 0] = (byte)crc;
      this.data[OffCrc + 1] = (byte)(crc >> 8);
      this.data[OffCrc + 2] = (byte)(crc >> 16);
      this.data[OffCrc + 3] = (byte)(crc >> 24);

      File.WriteAllBytes(this.FileName, this.data);
    }
    #endregion

    #region GetChannelsToSave()
    private static List<Channel> GetChannelsToSave(ChannelList list)
    {
      // when a reference list was applied, the list may contain proxy entries for missing channels, which must be ignored
      return list.GetChannelsByNewOrder().OfType<Channel>().Where(ch => !ch.IsProxy && !ch.IsDeleted && ch.NewProgramNr > 0).ToList();
    }
    #endregion

    #region EncodeName()
    private void EncodeName(byte[] buffer, int off, string name)
    {
      // keep the original single-byte DVB character set prefix (e.g. 0x05 for ISO 8859-9), otherwise use the default encoding without a prefix
      var encoding = this.DefaultEncoding;
      var prefix = buffer[off];
      var prefixLen = 0;
      if (prefix != 0 && prefix < 0x10)
      {
        var prefixEncoding = DvbStringDecoder.GetEncoding(prefix);
        if (prefixEncoding != null)
        {
          encoding = prefixEncoding;
          prefixLen = 1;
        }
      }

      // the name must be zero-terminated
      var bytes = encoding.GetBytes(name ?? "");
      var len = Math.Min(bytes.Length, LenServiceName - 1 - prefixLen);
      Array.Clear(buffer, off + prefixLen, LenServiceName - prefixLen);
      Array.Copy(bytes, 0, buffer, off + prefixLen, len);
    }
    #endregion

    #region SaveFavorites()
    private void SaveFavorites(List<Channel> tv, List<Channel> radio)
    {
      for (int fav = 0; fav < NumFavorites; fav++)
      {
        var subList = 1 + fav;
        var indices = new[] { tv, radio }
          .SelectMany(list => list.Where(ch => ch.GetPosition(subList) > 0).OrderBy(ch => ch.GetPosition(subList)))
          .Select(ch => (int)ch.RecordIndex)
          .Take(MaxFavoriteEntries)
          .ToList();

        var off = OffFavorites + fav * LenFavorite;
        var oldCount = Math.Min((int)this.GetWord(off + OffFavoriteCount), MaxFavoriteEntries);
        for (int i = 0; i < indices.Count; i++)
          this.SetWord(off + LenFavoriteName + i * 2, indices[i]);
        for (int i = indices.Count; i < oldCount; i++)
          this.SetWord(off + LenFavoriteName + i * 2, 0);
        this.SetWord(off + OffFavoriteCount, indices.Count);
        this.SetWord(off + OffFavoriteCount + 2, indices.Count);
      }
    }
    #endregion

    // common

    #region CalcChecksum()
    private uint CalcChecksum()
    {
      return Crc32.Normal.CalcCrc32(this.data, OffCrcData, EndOfData - OffCrcData);
    }
    #endregion

    #region GetWord(), SetWord(), GetPid(), GetString()
    private ushort GetWord(int offset)
    {
      return (ushort)(this.data[offset] | (this.data[offset + 1] << 8));
    }

    private void SetWord(int offset, int value)
    {
      this.data[offset] = (byte)value;
      this.data[offset + 1] = (byte)(value >> 8);
    }

    private int GetPid(int offset)
    {
      var pid = this.GetWord(offset);
      return pid == PidAutomatic ? 0 : pid;
    }

    /// <summary>
    /// reads a zero-terminated or zero-padded string, which may start with a DVB character set prefix
    /// </summary>
    private string GetString(int offset, int maxLen)
    {
      var len = 0;
      while (len < maxLen && this.data[offset + len] != 0)
        ++len;
      new DvbStringDecoder(this.DefaultEncoding).GetChannelNames(this.data, offset, len, out var text, out _);
      return text;
    }
    #endregion

    // framework support methods

    #region GetFileInformation()
    public override string GetFileInformation()
    {
      var sb = new StringBuilder(base.GetFileInformation());
      sb.AppendLine();
      sb.Append("number of satellites: ").AppendLine(this.satelliteCount.ToString());
      sb.Append("number of transponders: ").AppendLine(this.transponderCount.ToString());
      sb.Append("number of providers: ").AppendLine(this.providerCount.ToString());
      sb.Append("number of TV services: ").AppendLine(this.tvServiceCount.ToString());
      sb.Append("number of radio services: ").AppendLine((this.serviceCount - this.tvServiceCount).ToString());
      if (this.log.Length > 0)
        sb.AppendLine().Append(this.log);
      return sb.ToString();
    }
    #endregion
  }
}
