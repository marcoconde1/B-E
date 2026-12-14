using Game.Progress;
using UnityEngine;

namespace Game.UI
{
    /// <summary>
    /// Avisos del juego arriba a la derecha (maqueta_avisos, Pantallas.Aviso):
    ///   - ¡ARMA ROTA! DAÑO A LA MITAD / ¡ARMADURA ROTA! SIN PROTECCIÓN (marco de peligro)
    ///   - POCIONES LLENAS (3/3)
    ///   - ZONA II DESBLOQUEADA (marco de esencia), al vencer al jefe de la zona anterior
    /// Escucha los eventos de RunState y PlayerProgress; no hace falta ponerlo en ninguna escena.
    /// </summary>
    public static class AvisosJuego
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Iniciar()
        {
            // Sin recarga de dominio los eventos siguen suscritos de la vez anterior: primero se quitan.
            RunState.EquipmentBroke -= Roto;
            RunState.EquipmentBroke += Roto;
            RunState.PotionsFull -= PocionesLlenas;
            RunState.PotionsFull += PocionesLlenas;
            PlayerProgress.ZoneCompleted -= ZonaSuperada;
            PlayerProgress.ZoneCompleted += ZonaSuperada;
        }

        private static void Roto(string que, string id)
        {
            if (que == "arma")
                Pantallas.Aviso("¡ARMA ROTA! DAÑO A LA MITAD", PlayerHud.Icono(id), Pantallas.TipoAviso.Peligro);
            else
                Pantallas.Aviso("¡ARMADURA ROTA! SIN PROTECCIÓN", PlayerHud.Icono(id), Pantallas.TipoAviso.Peligro);
        }

        private static void PocionesLlenas()
        {
            var huecos = RunState.PotionSlots();
            Sprite icono = huecos.Count > 0 ? PlayerHud.Icono(huecos[huecos.Count - 1]) : null;
            Pantallas.Aviso($"POCIONES LLENAS ({RunState.TotalPotions}/{RunState.MaxPotions})", icono);
        }

        /// <summary>"zona1" superada → "ZONA II DESBLOQUEADA".</summary>
        private static void ZonaSuperada(string zona)
        {
            string numero = new string(System.Array.FindAll(zona.ToCharArray(), char.IsDigit));
            int n = int.TryParse(numero, out int z) ? z + 1 : 0;
            string texto = n > 0 ? $"ZONA {Romano(n)} DESBLOQUEADA" : "NUEVA ZONA DESBLOQUEADA";
            Pantallas.Aviso(texto, null, Pantallas.TipoAviso.Esencia);
        }

        private static string Romano(int n)
        {
            string[] r = { "", "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X" };
            return n < r.Length ? r[n] : n.ToString();
        }
    }
}
