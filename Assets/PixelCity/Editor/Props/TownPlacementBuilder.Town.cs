using System.Collections.Generic;

namespace PixelCity.EditorTools
{
    /// <summary>塊F：交差点のまわりの設備と、新しい建物の初期値（塊Fで埋める）。</summary>
    public static partial class TownPlacementBuilder
    {
        static List<NaturePlacement> DefaultStreetProps() => new List<NaturePlacement>();

        public static List<NaturePlacement> DefaultBuildings() => new List<NaturePlacement>();
    }
}
