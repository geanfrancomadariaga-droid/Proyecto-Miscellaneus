using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.Tilemaps;
using UnityEngine.UI;

// Distribución guardada por "Distribuir el bosque". Todo se lee de la escena: si se repinta o se
// mueve algo en el Editor, estas pruebas comprueban que el mapa sigue siendo jugable.
[Category("Integration")]
public class ForestLayoutTests : SampleDuelTestFixture
{
    protected override AsyncOperation LoadAdditive(int index)
    {
        GameSession.StartNew();
        return base.LoadAdditive(index);
    }

    [TearDown]
    public void EndSession()
    {
        GameSession.End();
    }

    [Test]
    public void EachIngredient_HasThreePoints_WithUniqueNames()
    {
        var pickups = All<IngredientPickup>();
        foreach (PotionEffect effect in new[] { PotionEffect.Fuego, PotionEffect.Escarcha, PotionEffect.Savia })
            Assert.That(pickups.Count(p => p.Ingredient == effect), Is.EqualTo(3), effect.ToString());
        Assert.That(pickups.Select(p => p.name).Distinct().Count(), Is.EqualTo(pickups.Length));
    }

    [Test]
    public void KeyPoints_AreOutsideObstacles_AndReachableOnFoot()
    {
        var points = KeyPoints();
        foreach (var (name, point) in points)
        {
            var blocking = Physics2D.OverlapBoxAll(point, new Vector2(.9f, .9f), 0f).Where(IsMapCollider).ToArray();
            Assert.That(blocking, Is.Empty, $"{name} en {point} está dentro de un obstáculo.");
        }

        // Búsqueda por celdas libres (sin árbol ni roca) desde el inicio del jugador.
        var map = sample.GetRootGameObjects().Single(go => go.name == "Mapa").transform;
        var solids = new[] { map.Find("Obstáculos"), map.Find("Bordes") }.Select(t => t.GetComponent<Tilemap>()).ToArray();
        Rect area = sample.GetRootGameObjects().Single(go => go.name == "Límites del mapa").GetComponent<MapBounds2D>().Area;
        var reached = Reachable(Cell(player.transform.position), solids, area);
        foreach (var (name, point) in points)
            Assert.That(reached.Contains(Cell(point)), Is.True, $"{name} en {point} no se alcanza caminando.");
    }

    [Test]
    public void SapPoints_StartHidden_AndAllAppearAfterFirstVictory()
    {
        var sap = All<IngredientPickup>().Where(p => p.Ingredient == PotionEffect.Savia).ToArray();
        Assert.That(sap.Any(p => p.gameObject.activeInHierarchy), Is.False);

        Supply();
        crafting.CraftFireBomb();
        sequence.BeginDuel();
        DefeatOpponent();

        Assert.That(sap.All(p => p.gameObject.activeInHierarchy), Is.True);
    }

    // Duelo real: el jugador pulsa RETAR desde el centro de la zona y no se solapa con el rival.
    [UnityTest]
    public IEnumerator ChallengeFromZone_PlayerAndRivalDoNotOverlap()
    {
        Supply();
        crafting.CraftFireBomb();
        var place = sample.GetRootGameObjects().Single(go => go.name == "Lugar del duelo");
        var body = player.GetComponent<Rigidbody2D>();
        body.position = place.GetComponent<BoxCollider2D>().bounds.center;
        body.linearVelocity = Vector2.zero;
        body.WakeUp();
        yield return new WaitForFixedUpdate();
        yield return new WaitForFixedUpdate();

        var prompt = All<InteractionPromptUI>().Single();
        var challenge = (Button)typeof(InteractionPromptUI).GetField("button", Private).GetValue(prompt);
        challenge.onClick.Invoke();
        Assert.That(sequence.Phase, Is.EqualTo(DuelPhase.Combat));
        yield return new WaitForFixedUpdate();

        var rivalCollider = sequence.OpponentHealth.GetComponent<Collider2D>();
        var playerCollider = player.GetComponent<Collider2D>();
        Assert.That(playerCollider.Distance(rivalCollider).distance, Is.GreaterThan(0f));
    }

    private (string, Vector2)[] KeyPoints()
    {
        var entrance = sample.GetRootGameObjects().Single(go => go.name == "Entrada a la tienda").transform;
        var place = sample.GetRootGameObjects().Single(go => go.name == "Lugar del duelo");
        var points = new List<(string, Vector2)>
        {
            ("Inicio", player.transform.position),
            ("Entrada a la tienda", entrance.position),
            ("Retorno de la tienda", entrance.Find("Retorno de la tienda").position),
            ("Zona de RETAR", place.GetComponent<BoxCollider2D>().bounds.center),
            ("Rival", rivals[0].transform.position),
        };
        points.AddRange(All<IngredientPickup>().Select(p => (p.name, (Vector2)p.transform.position)));
        return points.ToArray();
    }

    private static HashSet<Vector3Int> Reachable(Vector3Int start, Tilemap[] solids, Rect area)
    {
        bool Free(Vector3Int c) => c.x >= Mathf.FloorToInt(area.xMin) && c.x < Mathf.CeilToInt(area.xMax) &&
            c.y >= Mathf.FloorToInt(area.yMin) && c.y < Mathf.CeilToInt(area.yMax) && solids.All(t => !t.HasTile(c));
        var reached = new HashSet<Vector3Int>();
        var pending = new Queue<Vector3Int>();
        if (Free(start)) { reached.Add(start); pending.Enqueue(start); }
        var steps = new[] { Vector3Int.right, Vector3Int.left, Vector3Int.up, Vector3Int.down };
        while (pending.Count > 0)
        {
            var cell = pending.Dequeue();
            foreach (var step in steps)
            {
                var next = cell + step;
                if (Free(next) && reached.Add(next)) pending.Enqueue(next);
            }
        }
        return reached;
    }

    private static Vector3Int Cell(Vector2 point) =>
        new Vector3Int(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y), 0);

    private static bool IsMapCollider(Collider2D hit) =>
        hit != null && !hit.isTrigger && hit.transform.parent != null && hit.transform.parent.name == "Mapa";
}
