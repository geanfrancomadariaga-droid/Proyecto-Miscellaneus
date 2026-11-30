using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Tilemaps;
#if UNITY_EDITOR
using System.IO;
using UnityEditor;
#endif

// Mapa guardado por "Integrar mapa del bosque". No fija qué tiles hay pintados: se puede repintar a mano.
[Category("Integration")]
public class ForestMapTests : SampleDuelTestFixture
{
    [Test]
    public void SavedScene_HasGridWithGroundObstaclesAndBorders()
    {
        var map = RootNamed("Mapa");
        Assert.That(map.GetComponent<Grid>().cellSize, Is.EqualTo(new Vector3(1f, 1f, 0f)));

        var ground = Layer(map, "Suelo");
        Assert.That(ground.GetComponent<Collider2D>(), Is.Null, "El suelo no choca.");
        Assert.That(ground.GetUsedTilesCount(), Is.GreaterThan(0));
        foreach (var solid in new[] { Layer(map, "Obstáculos"), Layer(map, "Bordes") })
        {
            Assert.That(solid.GetComponent<TilemapCollider2D>().compositeOperation,
                Is.EqualTo(Collider2D.CompositeOperation.Merge), solid.name);
            Assert.That(solid.GetComponent<CompositeCollider2D>(), Is.Not.Null, solid.name);
            Assert.That(solid.GetComponent<Rigidbody2D>().bodyType, Is.EqualTo(RigidbodyType2D.Static), solid.name);
            Assert.That(solid.GetUsedTilesCount(), Is.GreaterThan(0), solid.name);
        }
    }

    [Test]
    public void Tiles_DrawBelowPlayerRivalsAndIngredients()
    {
        var tileRenderers = All<TilemapRenderer>();
        Assert.That(tileRenderers.Length, Is.EqualTo(3));
        int highestTile = tileRenderers.Max(r => r.sortingOrder);
        var sprites = new[] { player.GetComponent<SpriteRenderer>() }
            .Concat(rivals.Select(r => r.GetComponent<SpriteRenderer>()))
            .Concat(All<IngredientPickup>().Select(p => p.GetComponent<SpriteRenderer>()));
        foreach (var sprite in sprites)
        {
            Assert.That(sprite.sortingLayerID, Is.EqualTo(tileRenderers[0].sortingLayerID), sprite.name);
            Assert.That(sprite.sortingOrder, Is.GreaterThan(highestTile), sprite.name);
        }
    }

    [Test]
    public void PaintedTiles_UseTheTileset_AndOnlySolidLayersCollide()
    {
        var map = RootNamed("Mapa");
        AssertTiles(Layer(map, "Suelo"), Tile.ColliderType.None, collides: false);
        AssertTiles(Layer(map, "Obstáculos"), Tile.ColliderType.None, collides: true);
        AssertTiles(Layer(map, "Bordes"), Tile.ColliderType.None, collides: true);
    }

    [Test]
    public void MapLimits_CoverThePaintedMap()
    {
        Rect area = RootNamed("Límites del mapa").GetComponent<MapBounds2D>().Area;
        foreach (var tilemap in All<Tilemap>())
        {
            BoundsInt cells = tilemap.cellBounds;
            Vector2 min = tilemap.CellToWorld(cells.min), max = tilemap.CellToWorld(cells.max);
            Assert.That(min.x >= area.xMin - .001f && min.y >= area.yMin - .001f &&
                max.x <= area.xMax + .001f && max.y <= area.yMax + .001f, Is.True, $"{tilemap.name} {min}-{max} en {area}");
        }
    }

    // Comprueba la forma física real: borde sólido e interior libre (sin rellenar por error).
    [Test]
    public void Border_IsSolid_InteriorIsFree_AndPlayerStartsOutsideObstacles()
    {
        Rect area = RootNamed("Límites del mapa").GetComponent<MapBounds2D>().Area;
        Assert.That(SolidAt(new Vector2(area.xMin + .5f, area.center.y)), Is.True, "Borde izquierdo");
        Assert.That(SolidAt(new Vector2(area.xMax - .5f, area.center.y)), Is.True, "Borde derecho");
        Assert.That(SolidAt(new Vector2(area.center.x, area.yMax - .5f)), Is.True, "Borde superior");
        Assert.That(SolidAt(new Vector2(area.center.x, area.yMin + .5f)), Is.True, "Borde inferior");

        Vector2 start = player.transform.position;
        var blocking = Physics2D.OverlapBoxAll(start, new Vector2(.9f, .9f), 0f).Where(IsMapCollider).ToArray();
        Assert.That(blocking, Is.Empty, "El jugador empieza fuera de los obstáculos.");
    }

    private bool SolidAt(Vector2 point) => Physics2D.OverlapPointAll(point).Any(IsMapCollider);

    private bool IsMapCollider(Collider2D hit) =>
        hit != null && !hit.isTrigger && hit.transform.parent != null && hit.transform.parent.name == "Mapa";

    private static void AssertTiles(Tilemap tilemap, Tile.ColliderType none, bool collides)
    {
        var used = new TileBase[tilemap.GetUsedTilesCount()];
        tilemap.GetUsedTilesNonAlloc(used);
        foreach (var tile in used.Cast<Tile>())
        {
            Assert.That(tile.sprite, Is.Not.Null, tile.name);
            Assert.That(tile.sprite.texture.name, Is.EqualTo("tilemap_packed"), tile.name);
            Assert.That(tile.colliderType != none, Is.EqualTo(collides), $"{tilemap.name}: {tile.name}");
        }
    }

    private static Tilemap Layer(GameObject map, string name) => map.transform.Find(name).GetComponent<Tilemap>();

    private GameObject RootNamed(string name) => sample.GetRootGameObjects().Single(go => go.name == name);
}

#if UNITY_EDITOR
// Importación del tileset y Tiles propios: el arte se cambia cambiando el sprite de cada Tile.
[Category("Integration")]
public class ForestTilesetTests
{
    private const string TilesetPath = "Assets/Art/ThirdParty/Kenney_MonochromeRPG/tilemap_packed.png";

    [Test]
    public void Tileset_Is16PixelsPerUnit_Point_Uncompressed_Sliced17x8_WithLicense()
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(TilesetPath);
        Assert.That(importer.textureType, Is.EqualTo(TextureImporterType.Sprite));
        Assert.That(importer.spriteImportMode, Is.EqualTo(SpriteImportMode.Multiple));
        Assert.That(importer.spritePixelsPerUnit, Is.EqualTo(16f));
        Assert.That(importer.filterMode, Is.EqualTo(FilterMode.Point));
        Assert.That(importer.textureCompression, Is.EqualTo(TextureImporterCompression.Uncompressed));
        Assert.That(importer.mipmapEnabled, Is.False);

        var sprites = AssetDatabase.LoadAllAssetsAtPath(TilesetPath).OfType<Sprite>().ToArray();
        Assert.That(sprites.Length, Is.EqualTo(17 * 8));
        Assert.That(sprites.All(s => s.rect.width == 16f && s.rect.height == 16f), Is.True);
        Assert.That(File.Exists(Path.Combine(Path.GetDirectoryName(TilesetPath), "License.txt")), Is.True);
    }

    [TestCase("Suelo", false)]
    [TestCase("Camino", false)]
    [TestCase("Arbol", true)]
    [TestCase("Pino", true)]
    [TestCase("ArbolBorde", true)]
    [TestCase("Roca", true)]
    public void Tile_ExistsByFunction_WithSpriteAndCollision(string name, bool solid)
    {
        var tile = AssetDatabase.LoadAssetAtPath<Tile>($"Assets/Art/Tiles/{name}.asset");
        Assert.That(tile, Is.Not.Null, name);
        Assert.That(tile.sprite, Is.Not.Null, name);
        Assert.That(tile.colliderType != Tile.ColliderType.None, Is.EqualTo(solid), name);
    }
}
#endif
