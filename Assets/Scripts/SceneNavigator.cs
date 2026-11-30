using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Cambia de escena segun NavigationRule. Es un componente de escena, sin DontDestroyOnLoad:
/// se destruye con su escena, asi que la escena nueva empieza con isLoading en false.
/// </summary>
[DisallowMultipleComponent]
public class SceneNavigator : MonoBehaviour
{
    // LoadScene termina en un frame posterior: ignorar llamadas repetidas hasta entonces.
    private bool isLoading;

    public bool IsLoading => isLoading;

    /// <summary>Viaja desde la escena activa si la regla lo permite y el destino se puede cargar.</summary>
    public NavigationResult TryGo(GameScene destination)
    {
        if (isLoading)
            return NavigationResult.Reject(NavigationRejection.CargaEnCurso);
        if (!GameSceneNames.TryGetScene(GetActiveSceneName(), out GameScene origin))
            return NavigationResult.Reject(NavigationRejection.OrigenDesconocido);

        GameSessionData session = GameSession.Current;
        // Sin partida la fase no importa: la regla rechaza primero por SinPartida.
        DuelPhase phase = session != null ? session.Phase : DuelPhase.Menu;
        NavigationResult result = NavigationRule.Evaluate(origin, destination, session != null, phase);
        if (!result.Allowed)
            return result;

        string sceneName = GameSceneNames.GetSceneName(destination);
        if (!EnsureLoadable(sceneName))
            return NavigationResult.Reject(NavigationRejection.EscenaNoDisponible);

        StartLoading(sceneName);
        return result;
    }

    /// <summary>
    /// Empieza una partida nueva desde MainMenu y carga el Bosque. Todo se comprueba
    /// antes de GameSession.StartNew(): un rechazo no crea ni reemplaza la partida.
    /// </summary>
    public NavigationResult TryStartNewGame()
    {
        if (isLoading)
            return NavigationResult.Reject(NavigationRejection.CargaEnCurso);
        if (!GameSceneNames.TryGetScene(GetActiveSceneName(), out GameScene origin))
            return NavigationResult.Reject(NavigationRejection.OrigenDesconocido);

        NavigationResult result = NavigationRule.EvaluateStart(origin);
        if (!result.Allowed)
            return result;

        string sceneName = GameSceneNames.GetSceneName(GameScene.Bosque);
        if (!EnsureLoadable(sceneName))
            return NavigationResult.Reject(NavigationRejection.EscenaNoDisponible);

        GameSession.StartNew();
        StartLoading(sceneName);
        return result;
    }

    private bool EnsureLoadable(string sceneName)
    {
        if (CanLoadScene(sceneName))
            return true;

        Debug.LogError($"SceneNavigator: no se puede cargar la escena '{sceneName}'. Incluyela y " +
            "habilitala en la Scene List del Build Profile activo o en su lista compartida.", this);
        return false;
    }

    private void StartLoading(string sceneName)
    {
        // Marcar antes de cargar impide que una segunda llamada entre mientras tanto.
        isLoading = true;
        LoadScene(sceneName);
    }

    // Solo estas operaciones se sustituyen en pruebas; no cargan escenas en el Test Runner.
    protected virtual string GetActiveSceneName() => SceneManager.GetActiveScene().name;

    protected virtual bool CanLoadScene(string sceneName) =>
        !string.IsNullOrEmpty(sceneName) && Application.CanStreamedLevelBeLoaded(sceneName);

    protected virtual void LoadScene(string sceneName) =>
        SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
}
