using System;

/// <summary>Escenas del juego. Solo nombra destinos; las reglas estan en NavigationRule.</summary>
public enum GameScene { MainMenu, Bosque, Tienda, Alquimia, Resultado }

/// <summary>Tabla unica entre GameScene y el nombre de la escena en la Scene List.</summary>
public static class GameSceneNames
{
    // Temporal: el Bosque sigue siendo SampleScene hasta el renombrado final.
    public const string BosqueSceneName = "SampleScene";

    /// <summary>Nombre de la escena; null si el valor no pertenece al enum.</summary>
    public static string GetSceneName(GameScene scene)
    {
        switch (scene)
        {
            case GameScene.MainMenu: return "MainMenu";
            case GameScene.Bosque: return BosqueSceneName;
            case GameScene.Tienda: return "Tienda";
            case GameScene.Alquimia: return "Alquimia";
            case GameScene.Resultado: return "Resultado";
            default: return null;
        }
    }

    /// <summary>Busca la GameScene de un nombre de escena; false si no es una escena del juego.</summary>
    public static bool TryGetScene(string sceneName, out GameScene scene)
    {
        foreach (GameScene candidate in (GameScene[])Enum.GetValues(typeof(GameScene)))
        {
            if (GetSceneName(candidate) == sceneName)
            {
                scene = candidate;
                return true;
            }
        }

        scene = default;
        return false;
    }
}
