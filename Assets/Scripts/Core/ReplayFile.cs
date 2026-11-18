using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace BattleReplay.Core
{
    /// <summary>一份 .replay 的解析结果（A/B/C 通用）。</summary>
    public class ReplayData
    {
        public RecordMode Mode;
        public float FixedDt = 0.02f;
        public ulong Seed;
        public uint TotalTicks;
        public int AnchorInterval = 120;
        public int FrameSize;
        public byte[] InitialSnapshot;
        public readonly List<Command> Commands = new List<Command>();
        public readonly List<byte[]> Frames = new List<byte[]>();
    }

    /// <summary>
    /// .replay 文件读写（version=2，三方案统一）：
    ///   [int32 headerLength][UTF-8 文本 header]
    ///   [int32 snapshotLength][初始快照]
    ///   [int32 commandCount][命令：type(byte) + dir(byte) + tick(uint32)]
    ///   [int32 frameCount][帧：每帧 frameSize 字节]
    /// 文本 header 用定长前缀包裹，避免文本/二进制混读的缓冲问题。
    /// </summary>
    public static class ReplayFile
    {
        public static void Save(string path, ReplayData data)
        {
            string header =
                "BRPLY\n" +
                "version=2\n" +
                "mode=" + ModeToStr(data.Mode) + "\n" +
                "fixedDt=" + data.FixedDt.ToString(CultureInfo.InvariantCulture) + "\n" +
                "seed=" + data.Seed + "\n" +
                "totalTicks=" + data.TotalTicks + "\n" +
                "anchorInterval=" + data.AnchorInterval + "\n" +
                "frameSize=" + data.FrameSize + "\n";
            byte[] headerBytes = Encoding.UTF8.GetBytes(header);

            using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
            using (var bw = new BinaryWriter(fs))
            {
                bw.Write(headerBytes.Length);
                bw.Write(headerBytes);

                bw.Write(data.InitialSnapshot.Length);
                bw.Write(data.InitialSnapshot);

                bw.Write(data.Commands.Count);
                foreach (var c in data.Commands)
                {
                    bw.Write((byte)c.Type);
                    bw.Write((byte)c.Dir);
                    bw.Write(c.Tick);
                }

                bw.Write(data.Frames.Count);
                foreach (var f in data.Frames) bw.Write(f);
            }
        }

        public static ReplayData Load(string path)
        {
            var data = new ReplayData();
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read))
            using (var br = new BinaryReader(fs))
            {
                int headerLen = br.ReadInt32();
                string header = Encoding.UTF8.GetString(br.ReadBytes(headerLen));
                ParseHeader(header, data);

                int snapLen = br.ReadInt32();
                data.InitialSnapshot = br.ReadBytes(snapLen);

                int cmdCount = br.ReadInt32();
                for (int i = 0; i < cmdCount; i++)
                {
                    var type = (CommandType)br.ReadByte();
                    var dir = (MoveDir)br.ReadByte();
                    uint tick = br.ReadUInt32();
                    data.Commands.Add(new Command(type, dir, tick));
                }

                int frameCount = br.ReadInt32();
                for (int i = 0; i < frameCount; i++)
                {
                    data.Frames.Add(br.ReadBytes(data.FrameSize));
                }
            }
            return data;
        }

        private static void ParseHeader(string header, ReplayData data)
        {
            foreach (var raw in header.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;

                int eq = line.IndexOf('=');
                if (eq < 0) continue;

                string key = line.Substring(0, eq);
                string value = line.Substring(eq + 1);
                switch (key)
                {
                    case "mode": data.Mode = StrToMode(value); break;
                    case "fixedDt": data.FixedDt = float.Parse(value, CultureInfo.InvariantCulture); break;
                    case "seed": data.Seed = ulong.Parse(value, CultureInfo.InvariantCulture); break;
                    case "totalTicks": data.TotalTicks = uint.Parse(value, CultureInfo.InvariantCulture); break;
                    case "anchorInterval": data.AnchorInterval = int.Parse(value, CultureInfo.InvariantCulture); break;
                    case "frameSize": data.FrameSize = int.Parse(value, CultureInfo.InvariantCulture); break;
                }
            }
        }

        private static string ModeToStr(RecordMode m)
        {
            switch (m)
            {
                case RecordMode.A_SnapshotEveryFrame: return "A";
                case RecordMode.C_Hybrid: return "C";
                default: return "B";
            }
        }

        private static RecordMode StrToMode(string s)
        {
            if (s == "A") return RecordMode.A_SnapshotEveryFrame;
            if (s == "C") return RecordMode.C_Hybrid;
            return RecordMode.B_CommandOnly;
        }
    }
}
