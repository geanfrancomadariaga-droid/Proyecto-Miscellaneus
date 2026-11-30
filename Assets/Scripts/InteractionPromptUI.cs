using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Boton contextual: se muestra con el Label del primer InteractionPoint disponible
/// y lo ejecuta al pulsarlo. Se actualiza solo con los eventos Changed.
/// </summary>
[DisallowMultipleComponent]
public sealed class InteractionPromptUI : MonoBehaviour
{
    [Tooltip("Por orden de prioridad: se muestra el primero que se pueda usar.")]
    [SerializeField] private InteractionPoint[] points;
    [SerializeField] private Button button;
    [SerializeField] private Text label;

    private InteractionPoint[] subscribedPoints;
    private Button subscribedButton;
    // Punto que muestra el boton ahora; es el unico que se ejecuta al pulsar.
    private InteractionPoint shown;

    private void OnEnable()
    {
        // Ocultar el boton nunca debe ocultar este componente: perderiamos los eventos.
        if (button != null && transform.IsChildOf(button.transform))
        {
            Debug.LogError("InteractionPromptUI: Button no puede ser este objeto ni un ancestro. " +
                "Coloca el componente fuera del boton.", this);
            enabled = false;
            return;
        }

        if (button == null || label == null || !ValidPoints())
        {
            Debug.LogError("InteractionPromptUI: asigna Button, Label y al menos un InteractionPoint " +
                "sin repetir en el Inspector. El componente se desactivara.", this);
            enabled = false;
            return;
        }

        subscribedPoints = (InteractionPoint[])points.Clone();
        subscribedButton = button;
        foreach (InteractionPoint point in subscribedPoints)
            point.Changed += Refresh;
        subscribedButton.onClick.AddListener(OnClick);
        Refresh();
    }

    private bool ValidPoints()
    {
        if (points == null || points.Length == 0)
            return false;
        for (int i = 0; i < points.Length; i++)
        {
            if (points[i] == null || Array.IndexOf(points, points[i]) != i)
                return false;
        }
        return true;
    }

    private void Refresh()
    {
        if (subscribedButton == null)
            return;

        shown = null;
        foreach (InteractionPoint point in subscribedPoints)
        {
            if (point != null && point.CanInteract)
            {
                shown = point;
                break;
            }
        }

        if (shown != null)
            label.text = shown.Label;
        subscribedButton.gameObject.SetActive(shown != null);
    }

    private void OnClick()
    {
        if (!isActiveAndEnabled || shown == null)
            return;

        // Si el punto dejo de estar disponible sin avisar, no se ejecuta otro en su lugar.
        InteractionPoint point = shown;
        if (point.CanInteract)
            point.Interact();
        Refresh();
    }

    private void OnDisable()
    {
        // Retirar de las fuentes originales aunque cambien los campos del Inspector.
        if (subscribedPoints != null)
        {
            foreach (InteractionPoint point in subscribedPoints)
            {
                if (point != null)
                    point.Changed -= Refresh;
            }
        }
        if (subscribedButton != null)
        {
            subscribedButton.onClick.RemoveListener(OnClick);
            subscribedButton.gameObject.SetActive(false);
        }
        subscribedPoints = null;
        subscribedButton = null;
        shown = null;
    }
}
