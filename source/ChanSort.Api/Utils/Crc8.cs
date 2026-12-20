namespace ChanSort.Api;

public class Crc8
{
  public static Crc8 SMBus => field ??= new Crc8(false, 0x07, 0x00, 0x00);
  public static Crc8 MaximDow => field ??= new Crc8(true, 0x31, 0x00, 0x00);
  public static Crc8 Autosar => field ??= new Crc8(false, 0x2F, 0xFF, 0xFF);
  public static Crc8 SaeJ1850 => field ??= new Crc8(false, 0x1D, 0xFF, 0xFF);
  public static Crc8 Rohc => field ??= new Crc8(true, 0x07, 0xFF, 0x00);


  private readonly bool reflected;
  private readonly byte init;
  private readonly byte poly;
  private readonly byte xorOut;

  public Crc8(bool reflected = false, byte poly = 0x31, byte init = 0xFF, byte xorOut = 0)
  {
    this.reflected = reflected;
    this.poly = reflected ? ReverseBits(poly) : poly;
    this.init = init;
    this.xorOut = xorOut;
  }

  public static byte ReverseBits(byte value)
  {
    byte result = 0;

    for (var i = 0; i < 8; i++)
    {
      result = (byte)((result << 1) | (value & 1));
      value >>= 1;
    }

    return result;
  }

  public byte Calc(byte[] data, int startOffset = 0, int length = -1)
  {
    if (length < 0)
      length = data.Length - startOffset;
    byte crc = init;
    for (int i = 0; i < length; i++)
    {
      crc ^= data[startOffset + i];

      for (int j = 0; j < 8; j++)
      {
        if (reflected)
          crc = (crc & 1) != 0 ? (byte)((crc >> 1) ^ poly) : (byte)(crc >> 1);
        else
          crc = (crc & 0x80) != 0 ? (byte)((crc << 1) ^ poly) : (byte)(crc << 1);
      }
    }

    return (byte)(crc ^ xorOut);
  }
}
