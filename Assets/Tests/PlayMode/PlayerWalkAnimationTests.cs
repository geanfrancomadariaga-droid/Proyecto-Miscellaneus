using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

// Animacion sin escena: la entrada se escribe en PlayerController y el tiempo avanza con Advance.
public class PlayerWalkAnimationTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private GameObject playerObject;
    private PlayerController controller;
    private PlayerWalkAnimation walk;
    private SpriteRenderer sprite;
    private InputActionAsset actions;
    private InputActionReference moveReference;
    private Sprite[] frames;
    private Texture2D texture;

    [SetUp]
    public void SetUp()
    {
        texture = new Texture2D(64, 16);
        frames = Enumerable.Range(0, 4)
            .Select(i => Sprite.Create(texture, new Rect(i * 16, 0, 16, 16), new Vector2(.5f, .5f), 16))
            .ToArray();

        // PlayerController necesita una accion Move para habilitarse (sin dispositivo: lee 0).
        actions = ScriptableObject.CreateInstance<InputActionAsset>();
        var move = actions.AddActionMap("Player").AddAction("Move", InputActionType.Value,
            expectedControlLayout: "Vector2");
        moveReference = InputActionReference.Create(move);

        playerObject = new GameObject("Player", typeof(SpriteRenderer), typeof(BoxCollider2D));
        playerObject.SetActive(false);
        playerObject.AddComponent<Rigidbody2D>().gravityScale = 0f;
        sprite = playerObject.GetComponent<SpriteRenderer>();
        controller = playerObject.AddComponent<PlayerController>();
        Set(controller, "moveActionReference", moveReference);
        walk = playerObject.AddComponent<PlayerWalkAnimation>();
        Set(walk, "target", sprite);
        Set(walk, "controller", controller);
        Set(walk, "front", frames);
        playerObject.SetActive(true);
    }

    [TearDown]
    public void TearDown()
    {
        Time.timeScale = 1f;
        Object.DestroyImmediate(playerObject);
        Object.DestroyImmediate(moveReference);
        Object.DestroyImmediate(actions);
        foreach (var frame in frames) Object.DestroyImmediate(frame);
        Object.DestroyImmediate(texture);
    }

    private static void Set(object target, string field, object value) =>
        target.GetType().GetField(field, Private).SetValue(target, value);

    private void Input(Vector2 value) => Set(controller, "movementInput", value);

    [Test]
    public void Idle_ShowsFrame0()
    {
        walk.Advance(1f);

        Assert.That(walk.IsWalking, Is.False);
        Assert.That(sprite.sprite, Is.SameAs(frames[0]));
    }

    [Test]
    public void Walking_StepsThroughFourFrames_At8PerSecond()
    {
        Input(Vector2.right);
        int[] expected = { 0, 1, 2, 3, 0 };
        var seen = new System.Collections.Generic.List<int>();
        walk.Advance(0f);
        seen.Add(walk.CurrentFrame);
        for (int i = 0; i < 4; i++)
        {
            walk.Advance(.125f); // un fotograma a 8 por segundo
            seen.Add(walk.CurrentFrame);
        }

        Assert.That(seen, Is.EqualTo(expected));
        Assert.That(sprite.sprite, Is.SameAs(frames[0]));
    }

    [Test]
    public void AnyDirection_UsesFrontFramesWhenOthersAreEmpty()
    {
        foreach (var direction in new[] { Vector2.up, Vector2.left, Vector2.right, Vector2.down })
        {
            Input(direction);
            Set(controller, "<LastMovementDirection>k__BackingField", direction);
            walk.Advance(.13f);
            Assert.That(frames, Does.Contain(sprite.sprite), direction.ToString());
        }
    }

    [Test]
    public void Stopping_ReturnsToFrame0_AndRestartsFromTheBeginning()
    {
        Input(Vector2.right);
        walk.Advance(.3f);
        Assert.That(walk.CurrentFrame, Is.EqualTo(2));

        Input(Vector2.zero);
        walk.Advance(.01f);
        Assert.That(walk.CurrentFrame, Is.Zero);
        Assert.That(sprite.sprite, Is.SameAs(frames[0]));

        Input(Vector2.right);
        walk.Advance(.1f);
        Assert.That(walk.CurrentFrame, Is.Zero, "Empieza otra vez por el fotograma 0.");
    }

    [Test]
    public void IdleSprite_IsUsedWhenAssigned()
    {
        var idle = Sprite.Create(texture, new Rect(0, 0, 16, 16), new Vector2(.5f, .5f), 16);
        Set(walk, "idle", idle);

        walk.Advance(0f);

        Assert.That(sprite.sprite, Is.SameAs(idle));
        Object.DestroyImmediate(idle);
    }

    [UnityTest]
    public IEnumerator Pause_FreezesTheAnimation()
    {
        Time.timeScale = 0f;
        yield return null;
        // En pausa Update recibe deltaTime 0.
        Assert.That(Time.deltaTime, Is.Zero);

        Input(Vector2.right);
        walk.Advance(.13f);
        int frame = walk.CurrentFrame;
        Assert.That(frame, Is.EqualTo(1));
        for (int i = 0; i < 5; i++)
            walk.Advance(Time.deltaTime); // lo que haria Update cada frame en pausa

        Assert.That(walk.CurrentFrame, Is.EqualTo(frame), "Congelada.");
    }

    [Test]
    public void OnlyTheSpriteChanges_SlowTintKeepsTheColor_ColliderUntouched()
    {
        playerObject.SetActive(false);
        var effects = playerObject.AddComponent<PotionCombatEffects>();
        var tint = playerObject.AddComponent<SlowTint>();
        Set(tint, "target", sprite);
        Set(tint, "effects", effects);
        playerObject.SetActive(true);
        var box = playerObject.GetComponent<BoxCollider2D>();
        Vector2 size = box.size, offset = box.offset;
        Assert.That((bool)typeof(PotionCombatEffects).GetMethod("ApplySlow", Private)
            .Invoke(effects, new object[] { .5f, 5f }), Is.True);
        tint.Refresh();
        Color tinted = sprite.color;

        Input(Vector2.right);
        walk.Advance(.13f);
        walk.Advance(.13f);

        Assert.That(tint.IsTinted, Is.True);
        Assert.That(sprite.color, Is.EqualTo(tinted), "La animacion no toca el color.");
        Assert.That(sprite.sprite, Is.SameAs(frames[2]));
        Assert.That(box.size, Is.EqualTo(size));
        Assert.That(box.offset, Is.EqualTo(offset));
    }

    [Test]
    public void MissingFrames_ReportsErrorAndDisables()
    {
        playerObject.SetActive(false);
        Set(walk, "front", new Sprite[0]);
        LogAssert.Expect(LogType.Error, "PlayerWalkAnimation: asigna Target, Controller y los fotogramas de " +
            "Front en el Inspector. El componente se desactivara.");

        playerObject.SetActive(true);

        Assert.That(walk.enabled, Is.False);
    }

    // ---- T25: cuatro direcciones ----

    private Sprite[] Sheet(int row)
    {
        var sheet = Enumerable.Range(0, 4)
            .Select(i => Sprite.Create(texture, new Rect(i * 16, 0, 16, 16), new Vector2(.5f, .5f), 16)).ToArray();
        extra.AddRange(sheet);
        return sheet;
    }

    private readonly System.Collections.Generic.List<Sprite> extra = new System.Collections.Generic.List<Sprite>();
    private Sprite[] upFrames, rightFrames, leftFrames;

    private void UseFourSheets()
    {
        upFrames = Sheet(1);
        rightFrames = Sheet(2);
        leftFrames = Sheet(3);
        Set(walk, "up", upFrames);
        Set(walk, "right", rightFrames);
        Set(walk, "left", leftFrames);
    }

    [TearDown]
    public void DestroyExtraSprites()
    {
        foreach (var sprite in extra) Object.DestroyImmediate(sprite);
        extra.Clear();
    }

    [Test]
    public void AtStart_FacesFront()
    {
        UseFourSheets();
        walk.Advance(0f);

        Assert.That(walk.Facing, Is.EqualTo(WalkFacing.Facing.Front));
        Assert.That(sprite.sprite, Is.SameAs(frames[0]));
    }

    [Test]
    public void EachDirection_UsesItsOwnSheet()
    {
        UseFourSheets();
        var cases = new (Vector2 input, Sprite[] sheet)[]
        {
            (Vector2.up, upFrames), (Vector2.right, rightFrames), (Vector2.left, leftFrames), (Vector2.down, frames)
        };
        foreach (var (input, sheet) in cases)
        {
            Input(input);
            walk.Advance(.13f);
            Assert.That(sheet, Does.Contain(sprite.sprite), input.ToString());
        }
    }

    [Test]
    public void Stopping_KeepsFrame0OfTheLastDirection()
    {
        UseFourSheets();
        Input(Vector2.left);
        walk.Advance(.3f);

        Input(Vector2.zero);
        walk.Advance(.1f);

        Assert.That(walk.Facing, Is.EqualTo(WalkFacing.Facing.Left));
        Assert.That(sprite.sprite, Is.SameAs(leftFrames[0]), "No vuelve al frente.");
    }

    [Test]
    public void Diagonal_Tie_UsesTheSide()
    {
        UseFourSheets();
        Input(new Vector2(1f, 1f));
        walk.Advance(.01f);

        Assert.That(walk.Facing, Is.EqualTo(WalkFacing.Facing.Right));
        Assert.That(rightFrames, Does.Contain(sprite.sprite));
    }
}

#if UNITY_EDITOR
[Category("Integration")]
public class PlayerWalkImportTests
{
    [TestCase("Jugador_Caminata")]
    [TestCase("Jugador_Caminata_Atras")]
    [TestCase("Jugador_Caminata_Derecha")]
    [TestCase("Jugador_Caminata_Izquierda")]
    public void WalkSheet_FourFramesOf16_Point_16PPU_Uncompressed_Centered(string sheet)
    {
        string WalkPath = $"Assets/Art/Custom/{sheet}.png";
        var importer = (UnityEditor.TextureImporter)UnityEditor.AssetImporter.GetAtPath(WalkPath);
        Assert.That(importer.textureType, Is.EqualTo(UnityEditor.TextureImporterType.Sprite));
        Assert.That(importer.spriteImportMode, Is.EqualTo(UnityEditor.SpriteImportMode.Multiple));
        Assert.That(importer.spritePixelsPerUnit, Is.EqualTo(16f));
        Assert.That(importer.filterMode, Is.EqualTo(FilterMode.Point));
        Assert.That(importer.textureCompression, Is.EqualTo(UnityEditor.TextureImporterCompression.Uncompressed));
        Assert.That(importer.mipmapEnabled, Is.False);

        var sprites = UnityEditor.AssetDatabase.LoadAllAssetsAtPath(WalkPath).OfType<Sprite>()
            .OrderBy(s => s.name).ToArray();
        Assert.That(sprites.Select(s => s.name),
            Is.EqualTo(Enumerable.Range(0, 4).Select(i => $"{sheet}_{i}")));
        for (int i = 0; i < 4; i++)
        {
            Assert.That(sprites[i].rect, Is.EqualTo(new Rect(i * 16, 0, 16, 16)), sprites[i].name);
            Assert.That(sprites[i].pivot, Is.EqualTo(new Vector2(8f, 8f)), sprites[i].name);
            Assert.That(sprites[i].bounds.size.x, Is.EqualTo(1f).Within(.0001f), "1 unidad, como el cuadrado.");
        }
    }
}
#endif

// Lo que guarda "Integrar arte del jugador" en SampleScene.
[Category("Integration")]
public class PlayerWalkSceneTests : SampleDuelTestFixture
{
    [Test]
    public void Player_UsesWalkFrames_KeepsSizeColliderAndTint()
    {
        var renderer = player.GetComponent<SpriteRenderer>();
        Assert.That(renderer.sprite.name, Is.EqualTo("Jugador_Caminata_0"));
        Assert.That(player.transform.localScale, Is.EqualTo(Vector3.one));
        var box = player.GetComponent<BoxCollider2D>();
        Assert.That(box.size, Is.EqualTo(Vector2.one));
        Assert.That(box.offset, Is.EqualTo(Vector2.zero));

        var walk = player.GetComponent<PlayerWalkAnimation>();
        Assert.That(walk, Is.Not.Null);
        Assert.That(walk.enabled, Is.True);
        foreach (var (field, sheet) in new[] { ("front", "Jugador_Caminata"), ("up", "Jugador_Caminata_Atras"),
                     ("right", "Jugador_Caminata_Derecha"), ("left", "Jugador_Caminata_Izquierda") })
        {
            var list = (Sprite[])typeof(PlayerWalkAnimation).GetField(field, Private).GetValue(walk);
            Assert.That(list.Select(s => s.name), Is.EqualTo(Enumerable.Range(0, 4).Select(i => $"{sheet}_{i}")), field);
        }
        Assert.That(walk.Facing, Is.EqualTo(WalkFacing.Facing.Front), "Al empezar mira al frente.");
        Assert.That(typeof(PlayerWalkAnimation).GetField("target", Private).GetValue(walk), Is.SameAs(renderer));
        Assert.That(player.GetComponent<SlowTint>(), Is.Not.Null, "El tinte de Escarcha sigue en el jugador.");
    }
}

[Category("Unit")]
public class WalkFacingTests
{
    private const float Margin = .15f;

    [TestCase(0f, 1f, WalkFacing.Facing.Up)]
    [TestCase(0f, -1f, WalkFacing.Facing.Front)]
    [TestCase(1f, 0f, WalkFacing.Facing.Right)]
    [TestCase(-1f, 0f, WalkFacing.Facing.Left)]
    [TestCase(.9f, .3f, WalkFacing.Facing.Right)]
    [TestCase(-.3f, .9f, WalkFacing.Facing.Up)]
    public void DominantAxisWins(float x, float y, WalkFacing.Facing expected)
    {
        Assert.That(WalkFacing.Choose(new Vector2(x, y), WalkFacing.Facing.Front, Margin), Is.EqualTo(expected));
    }

    [TestCase(1f, 1f, WalkFacing.Facing.Right)]
    [TestCase(-1f, 1f, WalkFacing.Facing.Left)]
    [TestCase(1f, -1f, WalkFacing.Facing.Right)]
    [TestCase(-1f, -1f, WalkFacing.Facing.Left)]
    public void ExactDiagonal_IsLateral_EvenFromVertical(float x, float y, WalkFacing.Facing expected)
    {
        Assert.That(WalkFacing.Choose(new Vector2(x, y), WalkFacing.Facing.Up, Margin), Is.EqualTo(expected));
        Assert.That(WalkFacing.Choose(new Vector2(x, y), WalkFacing.Facing.Front, Margin), Is.EqualTo(expected));
    }

    [Test]
    public void Margin_SmallChangesNearDiagonal_DoNotFlicker()
    {
        // Mirando a la derecha, el vertical gana por poco: sigue de lado.
        var slightlyUp = new Vector2(.68f, .73f);
        Assert.That(WalkFacing.Choose(slightlyUp, WalkFacing.Facing.Right, Margin), Is.EqualTo(WalkFacing.Facing.Right));
        // Mirando arriba, el lateral pierde por poco: sigue arriba.
        var slightlySide = new Vector2(.70f, .71f);
        Assert.That(WalkFacing.Choose(slightlySide, WalkFacing.Facing.Up, Margin), Is.EqualTo(WalkFacing.Facing.Up));
        // Pasado el margen, si cambia.
        Assert.That(WalkFacing.Choose(new Vector2(.5f, .87f), WalkFacing.Facing.Right, Margin),
            Is.EqualTo(WalkFacing.Facing.Up));
    }

    [Test]
    public void Margin_ReversingOnTheSameAxis_ChangesAtOnce()
    {
        Assert.That(WalkFacing.Choose(Vector2.left, WalkFacing.Facing.Right, Margin), Is.EqualTo(WalkFacing.Facing.Left));
        Assert.That(WalkFacing.Choose(Vector2.down, WalkFacing.Facing.Up, Margin), Is.EqualTo(WalkFacing.Facing.Front));
    }

    [Test]
    public void NoMovement_KeepsCurrent()
    {
        Assert.That(WalkFacing.Choose(Vector2.zero, WalkFacing.Facing.Left, Margin), Is.EqualTo(WalkFacing.Facing.Left));
    }
}
