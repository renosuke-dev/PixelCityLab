using System;
using System.Collections.Generic;

namespace PixelCity.Behavior
{
    /// <summary>
    /// 歩道の網（点と線）。歩行者はこの線の上だけを歩く。経路は A* で探す。
    /// 点の数が数百になっても、経路は点の番号の組で覚えておくので、同じ区間は2回探さない。
    /// </summary>
    public sealed class WalkGraph
    {
        readonly List<Vec2> _nodes = new List<Vec2>();
        readonly List<List<int>> _links = new List<List<int>>();
        readonly Dictionary<long, List<int>> _pathCache = new Dictionary<long, List<int>>();

        public int NodeCount => _nodes.Count;
        public Vec2 this[int index] => _nodes[index];

        public int AddNode(Vec2 position)
        {
            _nodes.Add(position);
            _links.Add(new List<int>());
            _pathCache.Clear();
            return _nodes.Count - 1;
        }

        public void Connect(int a, int b)
        {
            if (a == b || _links[a].Contains(b)) return;
            _links[a].Add(b);
            _links[b].Add(a);
            _pathCache.Clear();
        }

        public IReadOnlyList<int> Neighbors(int node) => _links[node];

        /// <summary>線の一覧（a &lt; b の組で1回ずつ）。画面に歩道を作るときに使う。</summary>
        public IEnumerable<(int a, int b)> Edges()
        {
            for (int a = 0; a < _links.Count; a++)
                foreach (int b in _links[a])
                    if (a < b) yield return (a, b);
        }

        public int Nearest(Vec2 p)
        {
            int best = -1;
            double bestD = double.MaxValue;
            for (int i = 0; i < _nodes.Count; i++)
            {
                double d = Vec2.Distance(_nodes[i], p);
                if (d < bestD)
                {
                    bestD = d;
                    best = i;
                }
            }
            return best;
        }

        /// <summary>from から to までの点の番号の列（両端を含む）。つながっていなければ null。</summary>
        public IReadOnlyList<int> FindPath(int from, int to)
        {
            long key = ((long)from << 32) | (uint)to;
            if (_pathCache.TryGetValue(key, out var cached)) return cached;

            var path = AStar(from, to);
            _pathCache[key] = path;
            return path;
        }

        /// <summary>from から to までの道のり（マス）。つながっていなければ +∞。</summary>
        public double PathLength(int from, int to)
        {
            var path = FindPath(from, to);
            if (path == null) return double.PositiveInfinity;
            double length = 0;
            for (int i = 1; i < path.Count; i++) length += Vec2.Distance(_nodes[path[i - 1]], _nodes[path[i]]);
            return length;
        }

        List<int> AStar(int from, int to)
        {
            int n = _nodes.Count;
            var g = new double[n];
            var cameFrom = new int[n];
            var closed = new bool[n];
            for (int i = 0; i < n; i++)
            {
                g[i] = double.PositiveInfinity;
                cameFrom[i] = -1;
            }
            g[from] = 0;

            // 点の数が少ないので、優先度付きの列は使わず、毎回いちばん小さいものを探す（結果は同じで、順序が決まっている）
            var open = new List<int> { from };
            while (open.Count > 0)
            {
                int bestIndex = 0;
                double bestF = double.PositiveInfinity;
                for (int i = 0; i < open.Count; i++)
                {
                    int node = open[i];
                    double f = g[node] + Vec2.Distance(_nodes[node], _nodes[to]);
                    if (f < bestF || (f == bestF && node < open[bestIndex]))
                    {
                        bestF = f;
                        bestIndex = i;
                    }
                }

                int current = open[bestIndex];
                open.RemoveAt(bestIndex);
                if (current == to) break;
                if (closed[current]) continue;
                closed[current] = true;

                foreach (int next in _links[current])
                {
                    if (closed[next]) continue;
                    double candidate = g[current] + Vec2.Distance(_nodes[current], _nodes[next]);
                    if (candidate < g[next])
                    {
                        g[next] = candidate;
                        cameFrom[next] = current;
                        if (!open.Contains(next)) open.Add(next);
                    }
                }
            }

            if (from != to && cameFrom[to] < 0) return null;
            var path = new List<int>();
            for (int node = to; node >= 0; node = node == from ? -1 : cameFrom[node]) path.Add(node);
            path.Reverse();
            return path;
        }
    }
}
