using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace BattleReplay.Core
{
    /// <summary>一份 .replay 的解析结果（B 模式：种子 + 初始快照 + 命令流）。</summary>
    public class ReplayData
    {
        public string Mode = "B";
        public float FixedDt = 0.02f;
        public ulong Seed;
        public uint TotalTicks;
        public byte[] InitialSnapshot;
        public readonly List<Command> Commands = new List<Command>();
    }

    /// <summary>
    /// .replay 文件读写（混合格式）：
    ///   [int32 headerLength][UTF-8 文本 header]
    ///   [int32 snapshotLength][初始快照字节]
    ///   [int32 commandCount][命令：type(byte) + dir(byte) + tick(uint32)]
    /// 文本 header 用定长前缀包裹，避免文本/二进制混读的缓冲问题。
    /// </summary>
    public static class ReplayFile
    {
        public static void Save(string path, ulong seed, float fixedDt, uint totalTicks, byte[] initialSnapshot, List<Command> commands)
        {
            string header =
                "BRPLY\n" +
                "version=1\n" +
                "mode=B\n" +
                "fixedDt=" + fixedDt.ToString(CultureInfo.InvariantCulture) + "\n" +
                "seed=" + seed + "\n" +
                "totalTicks=" + totalTicks + "\n";
            byte[] headerBytes = Encoding.UTF8.GetBytes(header);

            using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
            using (var bw = new BinaryWriter(fs))
            {
                bw.Write(headerBytes.Length);
                bw.Write(headerBytes);
                bw.Write(initialSnapshot.Length);
                bw.Write(initialSnapshot);
                bw.Write(commands.Count);
                foreach (var c in commands)
                {
                    bw.Write((byte)c.Type);
                    bw.Write((byte)c.Dir);
                    bw.Write(c.Tick);
                }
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
                    case "mode": data.Mode = value; break;
                    case "fixedDt": data.FixedDt = float.Parse(value, CultureInfo.InvariantCulture); break;
                    case "seed": data.Seed = ulong.Parse(value, CultureInfo.InvariantCulture); break;
                    case "totalTicks": data.TotalTicks = uint.Parse(value, CultureInfo.InvariantCulture); break;
                }
            }
        }
    }
}
