# Guía de Arte Pixel-Art para Mani — Criaturas, Casas de Piedra, Forja y Castillo

Contrato compartido entre **Donovis** (`EntityRenderer.cs` / `EntityArtLayout.cs`) y **Mani** (Artista Pixel Art).

## 1. Atlas de sprites en mapa
* **Ruta exacta:** `Assets/Art/Entities/entities_atlas.png`
* **Dimensiones:** `128 x 96` píxeles (`8` columnas × `6` filas de `16 x 16` px cada casilla)
* **Importación:** `FilterMode.Point`, `Uncompressed`, `AlphaIsTransparency = true`, `Generate Mip Maps = false`.
* **Importante:** `EntityPixelArtGenerator.cs` solo regenera el PNG si no existe o si cambia el tamaño; cualquier `128x96` que edite Mani se conserva automáticamente.

### Mapa de casillas (16×16 px, fila 0 = fila superior del PNG)

| Fila | Col 0 | Col 1 | Col 2 | Col 3 | Col 4 | Col 5 | Col 6 | Col 7 |
|---|---|---|---|---|---|---|---|---|
| **Fila 0** | `0` Gallina reposo | `1` Gallina paso | `2` Vaca reposo | `3` Vaca paso | `4` Lobo reposo | `5` Lobo paso | `6` Recurso cargado* | `7` Camino de aldea |
| **Fila 1** | `8` Humano piel reposo* | `9` Humano piel paso* | `10` Túnica reposo* | `11` Túnica paso* | `12` Vestido reposo* | `13` Vestido paso* | `14` Chaleco reposo* | `15` Chaleco paso* |
| **Fila 2** | `16` Hoguera 0 | `17` Hoguera 1 | `18` Obra | `19` Casa P (paja) | `20` Casa M (paja) | `21` Casa G (paja) | `22` Banderín* | `23` Territorio* |
| **Fila 3** | `24` Establo vacas | `25` Establo gallinas | `26` Forja 0 | `27` Forja 1 | `28` **Castillo** | *(libre)* | *(libre)* | *(libre)* |
| **Fila 4** | `32` Pelo corto* | `33` Pelo melena* | `34` Pelo rizado* | `35` Pelo banda* | `36` Armadura cobre | `37` Espada cobre | `38` **Armadura hierro** | `39` **Espada hierro** |
| **Fila 5** | `40` **Casa P (piedra)** | `41` **Casa M (piedra)** | `42` **Casa G (piedra)** | *(libre)* | *(libre)* | *(libre)* | *(libre)* | *(libre)* |

*\*Las casillas con asterisco se dibujan en blanco/grises para que el motor las tiña dinámicamente.*
