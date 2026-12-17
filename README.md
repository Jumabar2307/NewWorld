# NewWorld

**NewWorld** es un simulador 2D pixel-art de creación de mundos y civilizaciones (inspirado en *WorldBox*), desarrollado en **Unity 6 (`6000.3.10f1`)**.

## Características principales

* **Creación y guardado de mundos:** Elige tamaño (*Pequeño 128x128*, *Mediano 256x256*, *Grande 512x512*) y semilla, continúa tu última partida o guarda hasta **6 islas con miniatura** en el *Cajón de Mundos*.
* **Terreno y Biomas vivos:** Las islas nacen con tierra virgen sin hierba; siembra **Bosque**, **Sabana**, **Jungla** o **Bosque mágico** y observa cómo la vegetación se expande de forma orgánica.
* **Ecosistema y recursos agotables:** Esparce semillas de **Árboles** (madera) y **Arbustos** (frutos), además de **Rocas**, **Cobre** y **Hierro**. Todos los recursos crecen y se agotan al ser recolectados o minados.
* **Animales y Aldeas humanas:**
  * **Gallinas, Vacas y Lobos** con comportamiento autónomo (pastoreo, huida, caza y reproducción).
  * **Humanos variados** (hombre/mujer, distintos peinados, tonos de piel y ropajes) que fundan aldeas con hoguera, trazan **caminos**, construyen **casas pequeñas, medianas y grandes** (que mejoran a **casas de piedra y madera** al superar las 10 casas), levantan **establos de vacas y gallinas**, construyen una **Forja** (armas y armaduras de cobre) y un **Castillo** (armas y armaduras de hierro), expanden su reino fundando **subaldeas aliadas** y combaten contra reinos rivales.
* **Poderes de dios e Inspector:** Invoca **Lluvia**, **Lluvia de semillas**, **Rayos** y **Meteoritos**, activa la vista de **Territorios** con nombres de aldeas e inspecciona cualquier aldea o persona en vivo.
* **Velocidades, audio y ajustes:** Controles `Pausa / x1 / x2 / x5 / x10`, música ambiental, efectos de sonido, ajustes de volumen y pantalla completa.

## Controles

| Acción | Control |
|---|---|
| Mover cámara | `WASD`, Flechas o arrastrar con Clic Derecho |
| Zoom | Rueda del ratón o teclas `Q` / `E` |
| Pintar / Soltar criaturas / Poderes | Clic Izquierdo |
| Tamaño del pincel | `Ctrl + Rueda` o botones `-` / `+` |
| Pausar / Reanudar | `Espacio` |
| Cambiar pestaña inferior | `Tab` |
| Selección rápida de herramienta | Teclas `1` a `7` |
| Ver Territorios y nombres | Botón `Territorios` o tecla `T` |
| Inspeccionar aldea o persona | Botón `Inspeccionar` o tecla `I` |
| Menú / Volver | `Escape` |

## Cómo generar el ejecutable único para Windows

1. Abre el proyecto en **Unity 6 (`6000.3.10f1`)**.
2. En el menú superior de Unity haz clic en **`NewWorld > Build Windows Release (Single EXE)`**.
3. Encontrarás el ejecutable único **`Builds/NewWorld.exe`** (con su icono pixel-art propio y sin necesidad de descomprimir nada) listo para subir a **GitHub Releases**.
