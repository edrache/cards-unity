using UnityEngine;
using UnityEngine.Tilemaps;

namespace OsrDungeon
{
    [RequireComponent(typeof(Tilemap))]
    public sealed class DungeonTileSeed : MonoBehaviour
    {
        public int Value { get; private set; }

        public Tilemap Floor { get; private set; }

        public void Set(int seed, Tilemap floor = null)
        {
            if (Value == seed && Floor == floor)
                return;

            Floor = floor;
            Value = seed;
            GetComponent<Tilemap>().RefreshAllTiles();
        }
    }
}
