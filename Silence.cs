using System;
using System.IO;
using System.Media;
class Silence : IDisposable
{
    MemoryStream stream = new MemoryStream();
    SoundPlayer player;
    public Silence()
    {
        var b = new BinaryWriter(stream);
        b.Write(0x46464952);
        b.Write(32036);
        b.Write(0x45564157);
        b.Write(0x20746d66);
        b.Write(16);
        b.Write((short)1);
        b.Write((short)1);
        b.Write(16000);
        b.Write(32000);
        b.Write((short)2);
        b.Write((short)16);
        b.Write(0x61746164);
        b.Write(32000);
        b.Write(new byte[32000]);
        stream.Position = 0;
        player = new SoundPlayer(stream);
        player.PlayLooping();
    }
    public void Dispose()
    {
        player.Stop();
        player.Dispose();
        stream.Dispose();
    }
}
