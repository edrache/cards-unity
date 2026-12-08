using UnityEngine;
using UnityEngine.Tilemaps;

namespace OsrDungeon
{
    [RequireComponent(typeof(Tilemap))]
    public sealed class DungeonTileSeed : MonoBehaviour
    {
        public int Value { get; private set; }

        public void Set(int seed)
        {
            if (Value == seed)
                return;

            Value = seed;
            GetComponent<Tilemap>().RefreshAllTiles();
        }
    }
}
