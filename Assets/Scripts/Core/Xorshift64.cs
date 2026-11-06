namespace BattleReplay.Core
{
    /// <summary>
    /// 确定性随机数生成器（xorshift64）。
    /// 状态为单个 ulong，可序列化写入锚点快照（System.Random 无法做到）。
    /// 全局唯一实例，禁止各系统各自使用 UnityEngine.Random。
    /// </summary>
    public struct Xorshift64
    {
        private ulong state;

        public Xorshift64(ulong seed)
        {
            // 种子为 0 时状态恒为 0 会退化，用固定非零值兜底；xorshift64 非零状态永不返回 0。
            state = (seed == 0) ? 0x9E3779B97F4A7C15UL : seed;
        }

        /// <summary>当前状态（用于写入锚点快照）。</summary>
        public ulong State => state;

        public ulong Next()
        {
            ulong x = state;
            x ^= x << 13;
            x ^= x >> 7;
            x ^= x << 17;
            state = x;
            return x;
        }

        /// <summary>返回 [minInclusive, maxExclusive) 区间整数。</summary>
        public int Range(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive) return minInclusive;
            ulong range = (ulong)(maxExclusive - minInclusive);
            return (int)(Next() % range) + minInclusive;
        }
    }
}
