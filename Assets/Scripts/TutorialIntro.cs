using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tutorial inicial sin cámara lenta: textos uno tras otro (avanzar, cámara, correr).
/// Ponlo en cualquier objeto vacío de la escena (o en ROACH). Cada paso se quita cuando el jugador hace la acción.
/// </summary>
public class TutorialIntro : MonoBehaviour
{
    [Serializable]
    public class Step
    {
        public TutorialAction action;
        public string message;
        [Tooltip("Segundos de stick mantenido para dar el paso por hecho.")]
        public float holdSeconds = 1.2f;
        [Tooltip("Pausa antes de mostrar el siguiente paso.")]
        public float pauseAfter = 1.5f;
    }

    [Tooltip("Stamina gratis durante el tutorial. Se apaga sola cuando Roach llega al Beacon.")]
    public bool freeStamina = true;
    public float startDelay = 1.5f;
    public List<Step> steps = new List<Step>
    {
        new Step { action = TutorialAction.MoveStick, message = "Mueve el joystick izquierdo {L} para avanzar", holdSeconds = 1.2f },
        new Step { action = TutorialAction.LookStick, message = "Mueve el joystick derecho {R} para mover la cámara", holdSeconds = 1.0f },
        new Step { action = TutorialAction.RunClick,  message = "Presiona el joystick izquierdo {L3} para correr", holdSeconds = 0f },
    };

    private int index = -1;
    private float timer;
    private float held;
    private bool showing;

    private void Start()
    {
        timer = startDelay;
        TutorialPrompt.FreeStamina = freeStamina;
    }

    private void OnDestroy()
    {
        TutorialPrompt.FreeStamina = false;
    }

    private void Update()
    {
        if (index >= steps.Count) return;

        if (!showing)
        {
            timer -= Time.unscaledDeltaTime;
            if (timer > 0f) return;
            index++;
            if (index >= steps.Count) return;
            held = 0f;
            showing = true;
            TutorialPrompt.Show(steps[index].message);
            return;
        }

        Step s = steps[index];
        if (TutorialInput.Check(s.action, ref held, s.holdSeconds))
        {
            showing = false;
            timer = s.pauseAfter;
            TutorialPrompt.Hide();
        }
    }
}