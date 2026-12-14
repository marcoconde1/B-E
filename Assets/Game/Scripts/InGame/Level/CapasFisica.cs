using UnityEngine;

/// <summary>
/// Al arrancar el juego: el jugador y los enemigos (y jefes, capa Enemy) no chocan físicamente, y los enemigos
/// tampoco chocan entre sí (se atraviesan en vez de empujarse o subirse unos encima de otros).
/// Así no se quedan uno encima del otro (el jugador solo cuenta como "en el suelo" sobre la capa Ground
/// y se bugeaba sobre la cabeza de un enemigo, igual que un enemigo encima del jugador).
/// Los golpes no dependen de esto: la espada, los ataques de los enemigos y su vista son consultas
/// (Overlap / Distance / Linecast), que no miran la matriz de colisiones.
/// </summary>
public static class CapasFisica
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Configurar()
    {
        int player = LayerMask.NameToLayer("Player");
        int enemy = LayerMask.NameToLayer("Enemy");
        if (player >= 0 && enemy >= 0) Physics2D.IgnoreLayerCollision(player, enemy, true);
        if (enemy >= 0) Physics2D.IgnoreLayerCollision(enemy, enemy, true);
    }
}
