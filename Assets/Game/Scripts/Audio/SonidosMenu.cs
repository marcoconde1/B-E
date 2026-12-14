using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.Audio
{
    /// <summary>
    /// Sonidos de los menús, para todos a la vez (se crea solo al arrancar el juego, no hay que ponerlo en escenas):
    ///   - "ui_mover": cambia el botón seleccionado (flechas, W/S, mando o pasar el ratón por encima).
    ///   - "ui_aceptar": se pulsa un botón o una casilla.
    /// "ui_volver" lo hacen sonar los menús al cerrarse con Esc (Sonido.MenuVolver()).
    /// Las pantallas montadas por código (Pantallas) los llaman a mano porque no usan botones de Unity.
    /// </summary>
    public class SonidosMenu : MonoBehaviour
    {
        private static SonidosMenu _instancia;

        private GameObject _anterior;
        private int _cambioDeEscenaEnFrame;
        private float _ultimoMover;
        private readonly HashSet<Selectable> _conectados = new HashSet<Selectable>();
        private int _ultimosSelectables = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Crear()
        {
            if (_instancia != null) return;
            var go = new GameObject("SonidosMenu");
            DontDestroyOnLoad(go);
            _instancia = go.AddComponent<SonidosMenu>();
        }

        private void OnEnable() => SceneManager.sceneLoaded += AlCargar;
        private void OnDisable() => SceneManager.sceneLoaded -= AlCargar;

        private void AlCargar(Scene escena, LoadSceneMode modo)
        {
            _anterior = null;
            _cambioDeEscenaEnFrame = Time.frameCount;
            _conectados.RemoveWhere(s => s == null);
            _ultimosSelectables = -1;
        }

        private void Update()
        {
            ConectarBotones();

            EventSystem es = EventSystem.current;
            GameObject actual = es != null ? es.currentSelectedGameObject : null;
            if (actual == _anterior) return;

            // Solo un cambio de un botón a otro (no la selección inicial al abrir un menú o cargar una escena).
            bool mover = _anterior != null && actual != null && Time.frameCount > _cambioDeEscenaEnFrame + 1 &&
                         actual.activeInHierarchy && _anterior.activeInHierarchy;
            _anterior = actual;
            if (mover) Mover();
        }

        /// <summary>Engancha "ui_aceptar" a los botones y casillas que aparezcan (menús que se abren, escenas nuevas).</summary>
        private void ConectarBotones()
        {
            int n = Selectable.allSelectableCount;
            if (n == _ultimosSelectables) return;
            _ultimosSelectables = n;
            foreach (Selectable s in Selectable.allSelectablesArray)
            {
                if (s == null || !_conectados.Add(s)) continue;
                if (s is Button b) b.onClick.AddListener(Sonido.MenuAceptar);
                else if (s is Toggle t) t.onValueChanged.AddListener(_ => Sonido.MenuAceptar());
                else if (s is Slider sl) sl.onValueChanged.AddListener(_ => Mover());
            }
        }

        private void Mover()
        {
            // Mantener pulsada una flecha (o arrastrar un deslizador) no debe sonar como una ráfaga.
            if (Time.unscaledTime - _ultimoMover < 0.05f) return;
            _ultimoMover = Time.unscaledTime;
            Sonido.MenuMover();
        }
    }
}
