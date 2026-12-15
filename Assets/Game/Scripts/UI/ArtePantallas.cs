using System;
using TMPro;
using UnityEngine;

namespace Game.UI
{
    /// <summary>
    /// Arte y textos de las pantallas completas (carga, muerte, victoria, créditos y confirmación).
    /// Está en Resources/ArtePantallas.asset y lo rellena solo el menú
    /// "Blood and Essence/Pantallas/Crear o actualizar el arte". Los textos se pueden cambiar en el Inspector.
    /// </summary>
    [CreateAssetMenu(menuName = "Blood and Essence/Arte de las pantallas")]
    public class ArtePantallas : ScriptableObject
    {
        [Serializable]
        public class SeccionCreditos
        {
            public string titulo;
            public string[] nombres;
        }

        [Header("Fuentes")]
        public TMP_FontAsset fuentePeque;
        public TMP_FontAsset fuenteTitulo;
        public Sprite logo;                         // menu_titulo (Blood and Essence)

        [Header("Comunes")]
        public Sprite[] tramado = new Sprite[17];   // transicion_tramado_00..16
        public Sprite oscurecer;                    // pantalla_oscurecer
        public Sprite iconoCristal;
        public Sprite iconoEsencia;

        [Header("Carga")]
        public Sprite[] cristalCarga = new Sprite[4];
        [TextArea] public string[] consejos =
        {
            "CONSEJO: LOS CRISTALES SE PIERDEN AL MORIR. GÁSTALOS.",
            "CONSEJO: LAS ESENCIAS NO SE PIERDEN. MEJORA EN LOS ALTARES.",
            "CONSEJO: PUEDES LLEVAR DOS ARMAS. CAMBIA CON F.",
            "CONSEJO: LA FORJA REPARA EL ARMA QUE LLEVAS EN LA MANO.",
            "CONSEJO: UN ARMA SIN GOLPES SE ROMPE. VIGILA SU BARRA.",
        };

        [Header("Muerte")]
        public Sprite muerteTitulo;

        [Header("Victoria")]
        public Sprite victoriaFondo;
        public Sprite victoriaTitulo1;
        public Sprite victoriaTitulo2;

        [Header("Créditos")]
        public Sprite creditosTitulo;
        public Sprite creditosGracias;
        public SeccionCreditos[] creditos =
        {
            new SeccionCreditos
            {
                titulo = "DESARROLLADO POR",
                nombres = new[] { "CARLOS DANIEL GUTIERREZ MIRANDA", "MARCO ANTONIO CONDE VALDEZ", "LUIS ANGEL SOLIZ TINDAL" },
            },
            new SeccionCreditos { titulo = "AGRADECIMIENTOS", nombres = new[] { "TODOS LOS QUE PROBARON EL JUEGO" } },
        };

        [Header("Confirmación")]
        public Sprite marcoSangre;                  // hud_marco_9slice_sangre
        public Sprite siNormal, siHover, siPulsado;
        public Sprite noNormal, noHover, noPulsado;

        [Header("Avisos (arriba a la derecha) y HUD")]
        public Sprite avisoNormal;                  // aviso_marco_normal
        public Sprite avisoPeligro;                 // aviso_marco_peligro
        public Sprite avisoEsencia;                 // aviso_marco_esencia
        public Sprite tecla;                        // hud_tecla (las teclas sobre los huecos del HUD)
        public Sprite jefeMarco;                    // hud_jefe_marco (9-slice)
        public Sprite jefeRelleno;                  // hud_barra_relleno_jefe
        public Sprite estela;                       // hud_barra_relleno_estela
        public Sprite vineta;                       // hud_vineta_vida (480 × 270)
    }
}
