using System;
using System.IO;
using System.Linq;
using System.Text;
using ChanSort;
using ChanSort.Api;
using ChanSort.Loader.Vantage;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Test.Loader;

namespace Test.Loader.Vantage
{
  [TestClass]
  public class VantageTest
  {
    #region file layout
    private const int OffCrc = 0x08;
    private const int OffCounts = 0x2950;
    private const int OffSatellites = 0x295C;
    private const int OffServices = 0x4EDC;
    private const int OffFavorites = 0xA12DC;
    private const int OffTransponders = 0xA2FB0;
    private const int OffProviders = 0xAEB30;
    private const int EndOfData = 0xB0430;
    private const int FileSize = 0xB0830;
    #endregion

    #region CreateTestFile()
    /// <summary>
    /// Creates a synthetic channel list with 4 TV and 2 radio channels on satellite and cable transponders
    /// </summary>
    private static string CreateTestFile(string name = "Channel 01-01-2026.si")
    {
      var data = new byte[FileSize];
      Encoding.ASCII.GetBytes("INTEKDGT").CopyTo(data, 0);
      new byte[] { 0x04, 0x01, 0x02, 0x03 }.CopyTo(data, 0x0C);
      for (int i = 0x44; i < 0x2754; i++)
        data[i] = 0xFF;

      // satellites
      SetSatellite(data, 0, "Astra 1E-2C", 192, 'E', 2);
      SetSatellite(data, 1, "Thor 2,3", 8, 'W', 1);
      SetSatellite(data, 2, "Cable", 0, 'E', 1);

      // transponders
      SetTransponder(data, 0, 0, 0, 1, 1019, 1, 11493, 22000);
      SetTransponder(data, 1, 0, 0, 0, 1089, 1, 12188, 27500);
      SetTransponder(data, 2, 1, 1, 0, 30, 70, 10872, 24500);
      SetTransponder(data, 3, 2, 0, 4, 0, 0, 346, 6900);

      // providers
      SetText(data, OffProviders + 0 * 16, "ARD");
      SetText(data, OffProviders + 1 * 16, "\u0005RTL World");

      // services: 4 TV, 2 radio, and a stale record behind the last valid one
      SetService(data, 0, 10301, 0, 0, 0x7FFF, 0x7FFF, 0x7FFF, 0x18, "Das Erste HD");
      SetService(data, 1, 12003, 1, 1, 0x7FFF, 0x7FFF, 0x7FFF, 0x10, "\u0005RTL Television");
      SetService(data, 2, 1508, 2, 2, 0x7FFF, 0x7FFF, 0x7FFF, 0x11, "NRK1");
      SetService(data, 3, 28006, 2, 3, 0x7FFF, 0x7FFF, 0x7FFF, 0x10, "K\u00F6ln TV");
      SetService(data, 4, 28450, 0, 0, 0x7FFF, 0x7FFF, 0x7FFF, 0x10, "Bayern 1");
      SetService(data, 5, 30198, 2, 1, 0x7FFF, 262, 256, 0x12, "Cadena SER");
      SetService(data, 6, 30198, 2, 1, 0x7FFF, 262, 256, 0x12, "Cadena SER");

      // favorite groups
      var favNames = new[] { "HD", "Sport", "Film", "Musik", "Einkaufen", "Kinder", "Erwachsene", "Bildung", "Drama" };
      for (int i = 0; i < favNames.Length; i++)
        SetText(data, OffFavorites + i * 820, favNames[i]);
      SetFavorites(data, 0, 2, 0);
      SetFavorites(data, 2, 1, 3, 5, 4);
      SetWord(data, OffFavorites + 2 * 820 + 16 + 4 * 2, 3); // stale entry behind the last valid one

      // counters: satellites, services, TV services, transponders, providers
      SetWord(data, OffCounts + 0, 3);
      SetWord(data, OffCounts + 2, 6);
      SetWord(data, OffCounts + 4, 4);
      SetWord(data, OffCounts + 6, 4);
      SetWord(data, OffCounts + 8, 3);

      // trailer
      BitConverter.GetBytes(0x8725E678u).CopyTo(data, FileSize - 40);
      BitConverter.GetBytes(40).CopyTo(data, FileSize - 36);
      SetText(data, FileSize - 32, "vantage_LCP_022700.dlp");

      BitConverter.GetBytes(Crc32.Normal.CalcCrc32(data, 0x0C, EndOfData - 0x0C)).CopyTo(data, OffCrc);

      var path = Path.Combine(Path.GetTempPath(), "ChanSort_VantageTest", name);
      Directory.CreateDirectory(Path.GetDirectoryName(path));
      File.WriteAllBytes(path, data);
      return path;
    }

    private static void SetWord(byte[] data, int off, int value)
    {
      data[off] = (byte)value;
      data[off + 1] = (byte)(value >> 8);
    }

    private static void SetText(byte[] data, int off, string text)
    {
      Encoding.GetEncoding("iso-8859-9").GetBytes(text).CopyTo(data, off);
    }

    private static void SetSatellite(byte[] data, int index, string name, int position, char eastWest, int transponderCount)
    {
      var off = OffSatellites + index * 48;
      SetWord(data, off + 0, index);
      SetWord(data, off + 2, position);
      SetText(data, off + 4, name);
      SetWord(data, off + 20, transponderCount);
      SetWord(data, off + 24, 9750);
      SetWord(data, off + 26, 9750);
      SetWord(data, off + 28, 10600);
      SetWord(data, off + 30, 10600);
      data[off + 44] = (byte)eastWest;
    }

    private static void SetTransponder(byte[] data, int index, int satIndex, int polarity, int modulation, int tsid, int onid, int freq, int symbolRate)
    {
      var off = OffTransponders + index * 16;
      SetWord(data, off + 0, satIndex);
      data[off + 2] = (byte)polarity;
      data[off + 3] = (byte)modulation;
      SetWord(data, off + 4, tsid);
      SetWord(data, off + 8, onid);
      SetWord(data, off + 10, freq);
      SetWord(data, off + 12, symbolRate);
    }

    private static void SetService(byte[] data, int index, int sid, int provider, int transponder, int vpid, int apid, int pcrPid, int flags, string name)
    {
      var off = OffServices + index * 32;
      SetWord(data, off + 0, sid);
      SetWord(data, off + 2, provider);
      SetWord(data, off + 4, transponder);
      SetWord(data, off + 6, vpid);
      SetWord(data, off + 8, apid);
      SetWord(data, off + 10, pcrPid);
      SetWord(data, off + 14, flags);
      SetText(data, off + 16, name);
    }

    private static void SetFavorites(byte[] data, int favIndex, params int[] serviceIndices)
    {
      var off = OffFavorites + favIndex * 820;
      for (int i = 0; i < serviceIndices.Length; i++)
        SetWord(data, off + 16 + i * 2, serviceIndices[i]);
      SetWord(data, off + 816, serviceIndices.Length);
      SetWord(data, off + 818, serviceIndices.Length);
    }
    #endregion

    #region GetWord(), GetServiceName()
    private static int GetWord(byte[] data, int off) => data[off] | (data[off + 1] << 8);

    private static string GetServiceName(byte[] data, int index)
    {
      var off = OffServices + index * 32 + 16;
      return Encoding.GetEncoding("iso-8859-9").GetString(data, off, 16).TrimEnd('\0');
    }
    #endregion

    #region TestLoadingChannels
    [TestMethod]
    public void TestLoadingChannels()
    {
      var tempFile = CreateTestFile();
      var ser = new VantagePlugin().CreateSerializer(tempFile);
      ser.Load();
      var data = ser.DataRoot;
      data.ValidateAfterLoad();

      var tv = data.ChannelLists.Single(l => l.ShortCaption == "TV");
      var radio = data.ChannelLists.Single(l => l.ShortCaption == "Radio");
      Assert.AreEqual(4, tv.Count);
      Assert.AreEqual(2, radio.Count);

      var ard = tv.Channels.Single(ch => ch.Name == "Das Erste HD");
      Assert.AreEqual(1, ard.OldProgramNr);
      Assert.AreEqual(SignalSource.DvbS | SignalSource.Tv, ard.SignalSource);
      Assert.AreEqual(10301, ard.ServiceId);
      Assert.AreEqual(1019, ard.TransportStreamId);
      Assert.AreEqual(1, ard.OriginalNetworkId);
      Assert.AreEqual(0, ard.VideoPid);
      Assert.AreEqual("ARD", ard.Provider);
      Assert.AreEqual(11493m, ard.FreqInMhz);
      Assert.AreEqual(22000, ard.SymbolRate);
      Assert.AreEqual('H', ard.Polarity);
      Assert.AreEqual("Astra 1E-2C", ard.Satellite);
      Assert.AreEqual("19.2E", ard.SatPosition);
      Assert.AreEqual(false, ard.Encrypted);

      var rtl = tv.Channels.Single(ch => ch.Name == "RTL Television");
      Assert.AreEqual(2, rtl.OldProgramNr);
      Assert.AreEqual("RTL World", rtl.Provider);

      var nrk = tv.Channels.Single(ch => ch.Name == "NRK1");
      Assert.AreEqual(3, nrk.OldProgramNr);
      Assert.AreEqual('V', nrk.Polarity);
      Assert.AreEqual("0.8W", nrk.SatPosition);
      Assert.AreEqual(true, nrk.Encrypted);
      Assert.AreEqual("", nrk.Provider);

      var cable = tv.Channels.Single(ch => ch.Name == "K\u00F6ln TV");
      Assert.AreEqual(4, cable.OldProgramNr);
      Assert.AreEqual(SignalSource.DvbC | SignalSource.Tv, cable.SignalSource);
      Assert.AreEqual(346m, cable.FreqInMhz);
      Assert.AreEqual(6900, cable.SymbolRate);
      Assert.IsNull(cable.Satellite);

      var bayern = radio.Channels.Single(ch => ch.Name == "Bayern 1");
      Assert.AreEqual(1, bayern.OldProgramNr);
      Assert.AreEqual(SignalSource.DvbS | SignalSource.Radio, bayern.SignalSource);
      var ser2 = radio.Channels.Single(ch => ch.Name == "Cadena SER");
      Assert.AreEqual(2, ser2.OldProgramNr);
      Assert.AreEqual(262, ser2.AudioPid);
      Assert.AreEqual(256, ser2.PcrPid);

      // favorites: "HD" contains NRK1, Das Erste HD; "Film" contains RTL Television, Köln TV and the radio channels Cadena SER, Bayern 1
      Assert.AreEqual("HD", tv.GetFavListCaption(0));
      Assert.AreEqual("Film", radio.GetFavListCaption(2));
      Assert.AreEqual(1, nrk.GetOldPosition(1));
      Assert.AreEqual(2, ard.GetOldPosition(1));
      Assert.AreEqual(-1, rtl.GetOldPosition(1));
      Assert.AreEqual(1, rtl.GetOldPosition(3));
      Assert.AreEqual(2, cable.GetOldPosition(3));
      Assert.AreEqual(1, ser2.GetOldPosition(3));
      Assert.AreEqual(2, bayern.GetOldPosition(3));
    }
    #endregion

    #region TestSavingUnchangedListKeepsFileIdentical
    [TestMethod]
    public void TestSavingUnchangedListKeepsFileIdentical()
    {
      var tempFile = CreateTestFile();
      var original = File.ReadAllBytes(tempFile);

      var ser = new VantagePlugin().CreateSerializer(tempFile);
      ser.Load();
      ser.DataRoot.ValidateAfterLoad();
      ser.DataRoot.ApplyCurrentProgramNumbers();
      ser.Save();

      CollectionAssert.AreEqual(original, File.ReadAllBytes(tempFile));
    }
    #endregion

    #region TestReorderDeleteRenameAndFavorites
    [TestMethod]
    public void TestReorderDeleteRenameAndFavorites()
    {
      var tempFile = CreateTestFile();
      var plugin = new VantagePlugin();
      var ser = plugin.CreateSerializer(tempFile);
      ser.Load();
      var data = ser.DataRoot;
      data.ValidateAfterLoad();
      data.ApplyCurrentProgramNumbers();

      var tv = data.ChannelLists.Single(l => l.ShortCaption == "TV");
      var editor = new Editor { DataRoot = data, ChannelList = tv };

      // move "NRK1" (index 2) to the top, delete "Das Erste HD" (index 0), rename "RTL Television" (index 1) and "Köln TV" (index 3)
      var nrk = tv.Channels.Single(ch => ch.Name == "NRK1");
      editor.SetSlotNumber(new[] { nrk }, 1, false, false);
      tv.Channels.Single(ch => ch.Name == "Das Erste HD").NewProgramNr = -1;
      data.AssignNumbersToUnsortedAndDeletedChannels(UnsortedChannelMode.Delete);
      tv.Channels.Single(ch => ch.Name == "RTL Television").Name = "RTL \u015E"; // U+015E exists in ISO 8859-9 only
      tv.Channels.Single(ch => ch.Name == "K\u00F6ln TV").Name = "A very long channel name";

      ser.Save();

      var bytes = File.ReadAllBytes(tempFile);
      Assert.AreEqual(5, GetWord(bytes, OffCounts + 2));
      Assert.AreEqual(3, GetWord(bytes, OffCounts + 4));
      Assert.AreEqual("NRK1", GetServiceName(bytes, 0));
      Assert.AreEqual("\u0005RTL \u015E", GetServiceName(bytes, 1)); // character set prefix is preserved
      Assert.AreEqual("A very long cha", GetServiceName(bytes, 2)); // truncated to 15 characters + terminating zero
      Assert.AreEqual("Bayern 1", GetServiceName(bytes, 3));
      Assert.AreEqual("Cadena SER", GetServiceName(bytes, 4));
      Assert.AreEqual("", GetServiceName(bytes, 5)); // record of the deleted service is cleared
      Assert.AreEqual(1508, GetWord(bytes, OffServices));

      // "HD": only NRK1 remains; "Film": RTL (1), Köln TV (2), Cadena SER (4), Bayern 1 (3) - TV before radio
      Assert.AreEqual(1, GetWord(bytes, OffFavorites + 816));
      Assert.AreEqual(1, GetWord(bytes, OffFavorites + 818));
      Assert.AreEqual(0, GetWord(bytes, OffFavorites + 16));
      Assert.AreEqual(0, GetWord(bytes, OffFavorites + 18));
      var film = OffFavorites + 2 * 820;
      Assert.AreEqual(4, GetWord(bytes, film + 816));
      CollectionAssert.AreEqual(new[] { 1, 2, 4, 3 }, Enumerable.Range(0, 4).Select(i => GetWord(bytes, film + 16 + i * 2)).ToArray());

      // reload, which also validates the checksum
      ser = plugin.CreateSerializer(tempFile);
      ser.Load();
      data = ser.DataRoot;
      data.ValidateAfterLoad();
      tv = data.ChannelLists.Single(l => l.ShortCaption == "TV");
      var radio = data.ChannelLists.Single(l => l.ShortCaption == "Radio");
      Assert.AreEqual(3, tv.Count);
      Assert.AreEqual(2, radio.Count);
      nrk = tv.Channels.Single(ch => ch.Name == "NRK1");
      Assert.AreEqual(1, nrk.OldProgramNr);
      Assert.AreEqual(1, nrk.GetOldPosition(1));
      Assert.AreEqual("0.8W", nrk.SatPosition);
      Assert.AreEqual(2, tv.Channels.Single(ch => ch.Name == "RTL \u015E").OldProgramNr);
      Assert.AreEqual(3, tv.Channels.Single(ch => ch.Name == "A very long cha").OldProgramNr);
      Assert.AreEqual(1, radio.Channels.Single(ch => ch.Name == "Bayern 1").OldProgramNr);
    }
    #endregion

    #region TestSavingTwice
    [TestMethod]
    public void TestSavingTwice()
    {
      var tempFile = CreateTestFile();
      var ser = new VantagePlugin().CreateSerializer(tempFile);
      ser.Load();
      var data = ser.DataRoot;
      data.ValidateAfterLoad();
      data.ApplyCurrentProgramNumbers();

      var tv = data.ChannelLists.Single(l => l.ShortCaption == "TV");
      var editor = new Editor { DataRoot = data, ChannelList = tv };
      editor.SetSlotNumber(new[] { tv.Channels.Single(ch => ch.Name == "NRK1") }, 1, false, false);
      ser.Save();
      var first = File.ReadAllBytes(tempFile);
      ser.Save();

      CollectionAssert.AreEqual(first, File.ReadAllBytes(tempFile));
      Assert.AreEqual("NRK1", GetServiceName(first, 0));
      Assert.AreEqual("Das Erste HD", GetServiceName(first, 1));
    }
    #endregion

    #region TestChannelAndFavListEditing
    [TestMethod]
    public void TestChannelAndFavListEditing()
    {
      var tempFile = CreateTestFile();
      RoundtripTest.TestChannelAndFavListEditing(tempFile, new VantagePlugin());
    }
    #endregion

    #region TestInvalidFilesAreRejected
    [TestMethod]
    public void TestInvalidFilesAreRejected()
    {
      // a file with a different header is left to other loaders
      var tempFile = CreateTestFile("other.si");
      var bytes = File.ReadAllBytes(tempFile);
      bytes[0] = (byte)'X';
      File.WriteAllBytes(tempFile, bytes);
      var ex = Assert.ThrowsExactly<LoaderException>(() => new VantagePlugin().CreateSerializer(tempFile).Load());
      Assert.AreEqual(LoaderException.RecoveryMode.TryNext, ex.Recovery);

      // a file with an invalid checksum is refused
      tempFile = CreateTestFile("corrupt.si");
      bytes = File.ReadAllBytes(tempFile);
      bytes[OffServices + 16] ^= 0x20;
      File.WriteAllBytes(tempFile, bytes);
      ex = Assert.ThrowsExactly<LoaderException>(() => new VantagePlugin().CreateSerializer(tempFile).Load());
      Assert.AreEqual(LoaderException.RecoveryMode.Fail, ex.Recovery);
    }
    #endregion
  }
}
