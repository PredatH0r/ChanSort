using Microsoft.VisualStudio.TestTools.UnitTesting;
using ChanSort.Api;

namespace Test.Api;

[TestClass]
public class Crc8Test
{
  private static readonly byte[] data = "123456789"u8.ToArray();
  
  [TestMethod]
  public void TestSMBus()
  {
    Assert.AreEqual((byte)0xF4, Crc8.SMBus.Calc(data));
  }

  [TestMethod]
  public void TestMaximDow()
  {
    Assert.AreEqual((byte)0xA1, Crc8.MaximDow.Calc(data));
  }

  [TestMethod]
  public void TestAutosar()
  {
    Assert.AreEqual((byte)0xDF, Crc8.Autosar.Calc(data));
  }

  [TestMethod]
  public void TestSaeJ1850()
  {
    Assert.AreEqual((byte)0x4B, Crc8.SaeJ1850.Calc(data));
  }

  [TestMethod]
  public void TestRohc()
  {
    Assert.AreEqual((byte)0xD0, Crc8.Rohc.Calc(data));
  }
}
