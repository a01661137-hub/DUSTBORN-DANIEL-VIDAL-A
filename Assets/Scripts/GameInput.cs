using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Punto único de entrada de controles: teclado + mouse y mando (Xbox / GameSir en modo Xbox).
/// Los demás scripts le preguntan a esta clase en vez de leer Input directamente.
///
/// Mando:
///   Stick izq = mover · Stick der = cámara · RB = atacar · LB = escudo (mantener)
///   RT = parry (con el escudo arriba) · B = rodar (toque) · X = curarse · Mantener clic stick izq (L3) = correr (al soltarlo camina)
///   Clic stick der (R3) = fijar / soltar cámara
/// Requiere el paquete Input System y Active Input Handling = Both.
/// </summary>
public static class GameInput
{
    private const float StickDeadzone = 0.2f;

#if ENABLE_INPUT_SYSTEM
    private static Gamepad Pad => Gamepad.current;
#endif

    /// <summary>True si hay un mando conectado.</summary>
    public static bool PadConnected
    {
        get
        {
#if ENABLE_INPUT_SYSTEM
            return Pad != null;
#else
            return false;
#endif
        }
    }

    private static Vector2 ApplyDeadzone(Vector2 v)
    {
        float m = v.magnitude;
        if (m < StickDeadzone) return Vector2.zero;
        // Reescala para que justo después de la zona muerta empiece desde 0.
        return v.normalized * Mathf.Clamp01((m - StickDeadzone) / (1f - StickDeadzone));
    }

    /// <summary>Movimiento: stick izquierdo del mando o WASD / flechas.</summary>
    public static Vector2 Move
    {
        get
        {
#if ENABLE_INPUT_SYSTEM
            if (Pad != null)
            {
                Vector2 stick = ApplyDeadzone(Pad.leftStick.ReadValue());
                if (stick.sqrMagnitude > 0f) return stick;
            }
#endif
            return new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        }
    }

    /// <summary>Stick derecho (cámara), con zona muerta. Cero si no hay mando.</summary>
    public static Vector2 LookStick
    {
        get
        {
#if ENABLE_INPUT_SYSTEM
            if (Pad != null) return ApplyDeadzone(Pad.rightStick.ReadValue());
#endif
            return Vector2.zero;
        }
    }

    /// <summary>Atacar: clic izquierdo o RB.</summary>
    public static bool AttackDown
    {
        get
        {
#if ENABLE_INPUT_SYSTEM
            if (Pad != null && Pad.rightShoulder.wasPressedThisFrame) return true;
#endif
            return Input.GetMouseButtonDown(0);
        }
    }

    /// <summary>Escudo mantenido: tecla (clic derecho) o LB.</summary>
    public static bool GuardHeld(KeyCode key)
    {
#if ENABLE_INPUT_SYSTEM
        if (Pad != null && Pad.leftShoulder.isPressed) return true;
#endif
        return Input.GetKey(key);
    }

    /// <summary>El escudo se acaba de pulsar este fotograma.</summary>
    public static bool GuardDown(KeyCode key)
    {
#if ENABLE_INPUT_SYSTEM
        if (Pad != null && Pad.leftShoulder.wasPressedThisFrame) return true;
#endif
        return Input.GetKeyDown(key);
    }

    /// <summary>Parry: tecla (F) o gatillo derecho (RT).</summary>
    public static bool ParryDown(KeyCode key)
    {
#if ENABLE_INPUT_SYSTEM
        if (Pad != null && Pad.rightTrigger.wasPressedThisFrame) return true;
#endif
        return Input.GetKeyDown(key);
    }

    /// <summary>Ataque especial (contraataque tras un parry): tecla (G) o gatillo izquierdo (LT).</summary>
    public static bool SpecialDown(KeyCode key)
    {
#if ENABLE_INPUT_SYSTEM
        if (Pad != null && Pad.leftTrigger.wasPressedThisFrame) return true;
#endif
        return Input.GetKeyDown(key);
    }

    /// <summary>Ataque pesado: tecla (F) o gatillo derecho (RT). Es el mismo botón del parry; PlayerShield lo usa con el escudo arriba y PlayerCombat sin él.</summary>
    public static bool HeavyDown(KeyCode key)
    {
#if ENABLE_INPUT_SYSTEM
        if (Pad != null && Pad.rightTrigger.wasPressedThisFrame) return true;
#endif
        return Input.GetKeyDown(key);
    }

    /// <summary>Agarrarse a una pared / soltarse: tecla (E) o Y.</summary>
    public static bool ClimbDown(KeyCode key)
    {
#if ENABLE_INPUT_SYSTEM
        if (Pad != null && Pad.buttonNorth.wasPressedThisFrame) return true;
#endif
        return Input.GetKeyDown(key);
    }

    /// <summary>Saltar: tecla (Espacio) o A.</summary>
    public static bool JumpDown(KeyCode key)
    {
#if ENABLE_INPUT_SYSTEM
        if (Pad != null && Pad.buttonSouth.wasPressedThisFrame) return true;
#endif
        return Input.GetKeyDown(key);
    }

    /// <summary>Rodar: tecla o B (solo toque).</summary>
    public static bool RollDown(KeyCode key)
    {
#if ENABLE_INPUT_SYSTEM
        if (Pad != null && Pad.buttonEast.wasPressedThisFrame) return true;
#endif
        return Input.GetKeyDown(key);
    }

    /// <summary>Curarse: tecla o X.</summary>
    public static bool HealDown(KeyCode key)
    {
#if ENABLE_INPUT_SYSTEM
        if (Pad != null && Pad.buttonWest.wasPressedThisFrame) return true;
#endif
        return Input.GetKeyDown(key);
    }

    /// <summary>Sacar / guardar las armas: tecla o D-pad arriba.</summary>
    public static bool ArmDown(KeyCode key)
    {
#if ENABLE_INPUT_SYSTEM
        if (Pad != null && Pad.dpad.up.wasPressedThisFrame) return true;
#endif
        return Input.GetKeyDown(key);
    }

    /// <summary>Fijar / soltar cámara: tecla, clic de rueda o R3.</summary>
    public static bool LockOnDown(KeyCode key)
    {
#if ENABLE_INPUT_SYSTEM
        if (Pad != null && Pad.rightStickButton.wasPressedThisFrame) return true;
#endif
        return Input.GetKeyDown(key) || Input.GetKeyDown(KeyCode.Mouse2);
    }

    /// <summary>Correr: mantener presionado el stick izquierdo (L3).</summary>
    public static bool RunHeld
    {
        get
        {
#if ENABLE_INPUT_SYSTEM
            return Pad != null && Pad.leftStickButton.isPressed;
#else
            return false;
#endif
        }
    }
}