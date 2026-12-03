using System.Linq;
using NUnit.Framework;
using UnityEngine;

#if UNITY_EDITOR
// Importacion de los sprites de ingredientes (T26).
[Category("Integration")]
public class IngredientArtImportTests
{
    [TestCase("Baya_de_fuego")]
    [TestCase("Baya_de_escarcha")]
    [TestCase("Savia")]
    public void Sprite_Single16_Point_16PPU_Uncompressed_Centered(string file)
    {
        string path = $"Assets/Art/Custom/{file}.png";
        var importer = (UnityEditor.TextureImporter)UnityEditor.AssetImporter.GetAtPath(path);
        Assert.That(importer.textureType, Is.EqualTo(UnityEditor.TextureImporterType.Sprite));
        Assert.That(importer.spriteImportMode, Is.EqualTo(UnityEditor.SpriteImportMode.Single));
        Assert.That(importer.spritePixelsPerUnit, Is.EqualTo(16f));
        Assert.That(importer.filterMode, Is.EqualTo(FilterMode.Point));
        Assert.That(importer.textureCompression, Is.EqualTo(UnityEditor.TextureImporterCompression.Uncompressed));
        Assert.That(importer.mipmapEnabled, Is.False);

        var sprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(path);
        Assert.That(sprite, Is.Not.Null);
        Assert.That(sprite.rect, Is.EqualTo(new Rect(0, 0, 16, 16)));
        Assert.That(sprite.pivot, Is.EqualTo(new Vector2(8f, 8f)));
        Assert.That(sprite.bounds.size.x, Is.EqualTo(1f).Within(.0001f), "1 unidad, como el cuadrado.");
    }
}
#endif

// Lo que guarda "Integrar arte de ingredientes" en SampleScene.
[Category("Integration")]
public class IngredientArtSceneTests : SampleDuelTestFixture
{
    private static string SpriteFor(PotionEffect effect) =>
        effect == PotionEffect.Fuego ? "Baya_de_fuego" : effect == PotionEffect.Escarcha ? "Baya_de_escarcha" : "Savia";

    [Test]
    public void NinePickups_UseTheirElementSprite_WhiteWithoutTint_SameSizeAndTrigger()
    {
        var pickups = All<IngredientPickup>();
        Assert.That(pickups.Length, Is.EqualTo(9));
        foreach (var pickup in pickups)
        {
            var renderer = pickup.GetComponent<SpriteRenderer>();
            Assert.That(renderer.sprite.name, Is.EqualTo(SpriteFor(pickup.Ingredient)), pickup.name);
            Assert.That(renderer.color, Is.EqualTo(Color.white), $"{pickup.name}: sin tinte");
            // Sprite mas grande (0,75)...
            Assert.That(pickup.transform.localScale, Is.EqualTo(new Vector3(.75f, .75f, 1f)), pickup.name);
            var box = pickup.GetComponent<BoxCollider2D>();
            Assert.That(box.isTrigger, Is.True, pickup.name);
            Assert.That(box.offset, Is.EqualTo(Vector2.zero), pickup.name);
            Assert.That(box.autoTiling, Is.False, pickup.name);
            // ...con la misma zona de recogida en el mundo que antes (1 x 1 a escala 0,4 = 0,4).
            Vector2 world = Vector2.Scale(box.size, pickup.transform.lossyScale);
            Assert.That(world.x, Is.EqualTo(.4f).Within(.0001f), pickup.name);
            Assert.That(world.y, Is.EqualTo(.4f).Within(.0001f), pickup.name);
        }
    }

    // Mientras espera para reaparecer el punto se oculta (no se oscurece ni cambia de color);
    // al reaparecer vuelve a verse blanco y opaco.
    [Test]
    public void Collected_HidesWithoutChangingColor_ReappearsWhiteAndOpaque()
    {
        var pickup = All<IngredientPickup>().First(p => p.name == "Pickup_Fuego_01");
        var renderer = pickup.GetComponent<SpriteRenderer>();
        Assert.That(renderer.enabled, Is.True);

        pickup.SendMessage("OnTriggerEnter2D", player.GetComponent<Collider2D>());
        Assert.That(renderer.enabled, Is.False, "Recogido: no disponible.");
        Assert.That(renderer.color, Is.EqualTo(Color.white));

        typeof(IngredientPickup).GetMethod("Show", Private).Invoke(pickup, null);
        Assert.That(renderer.enabled, Is.True);
        Assert.That(renderer.color, Is.EqualTo(Color.white));
        Assert.That(renderer.color.a, Is.EqualTo(1f));
    }
}
