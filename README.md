# Task-6-flat-files-and-graphs2026.2

## Taller 5 – Archivos planos y grafos: ruta del domiciliario

Programa de consola en C# / .NET 10 que lee el mapa de una ciudad (`city.txt`) y la lista de
recogidas y entregas (`packages.txt`) y le arma al domiciliario la ruta más corta que encuentra
para recoger y entregar los 30 paquetes. Indica paso a paso a dónde ir, qué hacer en cada punto,
por qué calles pasar y cuántos kilómetros recorre en total.

## Resultados

| Caso | Recorrido total |
|------|-----------------|
| Caso del taller (`city.txt`, `packages.txt`, inicio `D`) | **30.15 km** |
| Referencia del docente (inserción + reubicación + reinicios) | 30.38 km |
| Vecino más cercano sin mejoras (mismo caso) | 40.52 km (igual a la referencia del docente) |
| Ejemplo pequeño de la sección 6 (inicio `A`) | **2.44 km** (el óptimo) |

La ruta de 30.15 km queda en el rango del 100 % (≤ 32.00 km) y es más corta que la del docente.

| Reto opcional | Comando | Resultado |
|---------------|---------|-----------|
| 1. Capacidad de 5 paquetes | `dotnet run -- city.txt packages.txt D 5` | 39.83 km (nunca lleva más de 5) |
| 2. Regreso a la base | `dotnet run -- city.txt packages.txt D --regreso` | 31.93 km (termina en `D`) |
| 3. Solución exacta (7 paquetes) | `dotnet run -- city.txt packages_7.txt D` | Exacta 15.08 km = heurística 15.08 km |
| 4. Comparar estrategias | (siempre se imprime) | tabla con total y tiempo (`Stopwatch`) |
| 5. Exportar la ruta | (siempre se genera) | `route.txt` con `order,location,action,package,meters` |

---

## 1. Cómo compilar y ejecutar

Requisito: .NET 10 SDK (Visual Studio 2026).

La solución sigue la organización de la clase de Grafos: un proyecto **Backend** (biblioteca de
clases con toda la lógica, espacio de nombres `Backend`) y un proyecto **Frontend** (consola con un
`Program.cs` delgado que lee los datos, llama al backend e imprime).

```bash
# Desde la carpeta raíz (donde está flat-files-and-graphs.slnx)
dotnet build

# Ejecutar exactamente como lo pide el taller (desde la carpeta Frontend)
cd Frontend
dotnet run -- city.txt packages.txt D
dotnet run -- city_mini.txt packages_mini.txt A
```

También se puede ejecutar desde la raíz:

```bash
dotnet run --project Frontend -- city.txt packages.txt D
```

(Si una ruta relativa no existe en la carpeta actual, el programa la busca junto al ejecutable,
donde se copian los `.txt` al compilar).

**Sin argumentos** (`dotnet run`), el programa pide por consola la ruta de los dos archivos, la
posición inicial, la capacidad (Enter = sin límite) y si debe regresar a la posición inicial.

**Argumentos opcionales** (retos 1 y 2):

```bash
dotnet run -- city.txt packages.txt D 5            # capacidad: máximo 5 paquetes a la vez
dotnet run -- city.txt packages.txt D --regreso    # termina en la posición inicial
dotnet run -- city.txt packages.txt D 5 --regreso  # las dos cosas
```

**En Visual Studio:** abrir `flat-files-and-graphs.slnx`, clic derecho en `Frontend` → *Establecer como
proyecto de inicio*, y en *Propiedades → Depurar → Argumentos de la línea de comandos* escribir
`city.txt packages.txt D`. Para que la consola no se cierre al terminar, ejecutar con **Ctrl+F5**.

En modo **Release** tarda unos 5–7 segundos (en modo Debug es más lento, unos 13 segundos). El resultado siempre es el mismo
porque la parte aleatoria usa una semilla fija.

## 2. Estructura del proyecto

```
flat-files-and-graphs/
|-- flat-files-and-graphs.slnx
|-- README.md
|-- Backend/                      biblioteca de clases (namespace Backend)
|   |-- Edge.cs                   arista: From, To, Weight (de la clase de Grafos)
|   |-- Graph.cs                  grafo con lista de adyacencia (de la clase de Grafos)
|   |-- FlatFile.cs               lectura común: ignora comentarios y líneas en blanco, separa campos
|   |-- InputFileException.cs     error con nombre de archivo y número de línea
|   |-- CityFile.cs               carga y valida city.txt (TwoWay = dos aristas, OneWay = una)
|   |-- Package.cs                record Package(int Id, string Pickup, string Delivery)
|   |-- Stop.cs                   enum StopKind y record Stop(Location, Kind, PackageId)
|   |-- PackageFile.cs            carga packages.txt, valida y agrupa las tareas por paquete
|   |-- ShortestPaths.cs          Dijkstra con PriorityQueue y reconstrucción del camino
|   |-- RouteOptions.cs           capacidad, regreso a la base, semilla y número de reinicios
|   |-- RoutePlanner.cs           tabla de distancias, alcanzabilidad, heurística y búsqueda exacta
|   |-- RoutePrinter.cs           salida de la sección 5, tabla comparativa y route.txt
|-- Frontend/                     aplicación de consola (referencia a Backend)
    |-- Program.cs                argumentos / consola -> backend -> impresión
    |-- city.txt, packages.txt              archivos del taller
    |-- city_mini.txt, packages_mini.txt    ejemplo pequeño de la sección 6
    |-- packages_7.txt                      7 paquetes del mapa real, para comparar con la solución exacta
```

El código y sus comentarios están en inglés. Los mensajes al usuario y este informe, en español.

## 3. Cómo se modela el problema como grafo

| Concepto del problema | En el grafo |
|-----------------------|-------------|
| Ubicación (`A`, `B`, …, `CV`) | Vértice (`Graph<string>`) |
| Calle de doble sentido (`TwoWay`) | **Dos** aristas dirigidas: `from → to` y `to → from`, con la misma distancia |
| Calle de un solo sentido (`OneWay`) | **Una** arista dirigida: solo `from → to` |
| Largo de la calle en metros | Peso de la arista |

El grafo es **dirigido** (`new Graph<string>(directed: true)`) porque hay calles de un solo
sentido: si se modelara como no dirigido, el programa podría mandar al domiciliario en contravía.
Por eso la distancia de un punto a otro puede ser distinta a la de vuelta: de `AQ` a `BS` hay
250 m (una calle directa), pero de `BS` a `AQ` hay 1630 m porque hay que dar la vuelta.

Se usa **lista de adyacencia** (`Dictionary<string, List<Edge<string>>>`) porque el mapa es
disperso: 100 ubicaciones y 254 aristas dirigidas (112 × 2 + 30). Una matriz de adyacencia
tendría 100 × 100 = 10 000 celdas, casi todas vacías, y para recorrer los vecinos de un punto
habría que revisar la fila completa. Con la lista solo se revisan las calles que salen de ese punto,
que es lo que necesita Dijkstra.

## 4. Lectura y validación de los archivos

`FlatFile.ReadRecords` lee los dos archivos con las mismas reglas: ignora las líneas en blanco y
las que empiezan con `#`, separa los campos por coma y les quita los espacios. Devuelve cada línea
con su número, para que los errores digan exactamente dónde está el problema.

Antes de calcular nada se valida todo. Si algo falla, el programa se detiene con un mensaje claro:

| Validación | Ejemplo de mensaje |
|------------|--------------------|
| Línea con un número de campos incorrecto | `[city.txt, línea 2] Se esperaban 4 campos (from,to,distancia,sentido) y hay 3: "B,C,100".` |
| Distancia que no es un número positivo | `[city.txt, línea 2] La distancia "-5" no es un número positivo.` |
| Sentido distinto de `TwoWay` / `OneWay` | `[city.txt, línea 2] El sentido "Sideways" no es válido: debe ser TwoWay u OneWay.` |
| Calle repetida (`A,B` y `B,A` son la misma) | `[city.txt, línea 2] La calle entre B y A está repetida (ya aparece en la línea 1).` |
| Ubicación de un paquete que no existe | `[packages.txt, línea 2] La ubicación "Z" no existe en el mapa.` |
| Acción distinta de `Pickup` / `Delivery` | `[packages.txt, línea 2] La acción "Drop" no es válida: debe ser Pickup o Delivery.` |
| Número de paquete que no es entero > 0 | `[packages.txt, línea 1] El número de paquete "0" no es un entero mayor que 0.` |
| Dos recogidas (o dos entregas) del mismo paquete | `[packages.txt, línea 2] El paquete 1 tiene dos líneas de recogida (la otra está en la línea 1).` |
| Falta la recogida o la entrega | `[packages.txt, línea 3] Al paquete 2 le falta la línea de recogida (Pickup).` |
| Posición inicial que no existe | `La posición inicial "Q" no existe en el mapa.` |
| Punto no alcanzable, o del que no se puede salir | `Desde el punto C no se puede llegar a B respetando el sentido de las calles.` |
| Archivo inexistente / capacidad inválida | `No se encontró el archivo 'nofile.txt'.` / `la capacidad "0" no es un entero mayor que 0.` |

Detalles de diseño:

- **Calles repetidas:** cada calle se guarda con una clave que no depende del orden (`A|B`), así
  `A,B` y `B,A` se detectan como la misma calle sin importar su sentido.
- **Orden de las tareas:** `PackageFile` no supone que la recogida viene antes que la entrega ni
  que están juntas. Guarda las recogidas y las entregas en dos diccionarios por número de paquete
  y al final arma la lista de `Package`. Así una entrega puede aparecer antes que su recogida.
- **Alcanzabilidad:** con el Dijkstra de cada punto importante se revisa que desde la posición
  inicial se llegue a todos los puntos de recogida y entrega, y que desde cada uno de ellos se pueda
  llegar a todos los demás (por ejemplo, un punto al que se entra por una calle de un solo sentido y
  del que no se puede salir). Si se pide el regreso a la base, también se revisa que desde cada
  punto se pueda volver a la posición inicial.

## 5. Parte exacta: distancias con Dijkstra

### Por qué Dijkstra y no BFS

BFS encuentra el camino con **menos calles**, no el de **menos metros**. En este mapa las calles
miden entre 80 y 500 m, así que un camino con más calles puede ser más corto. Por ejemplo, en la
ruta calculada el tramo de `CH` a `CS` (770 m) pasa por cuatro calles
(`CH -> CJ -> CT -> BS -> CS`). Dijkstra sí tiene en cuenta los pesos, y como todas las distancias
son positivas, encuentra el camino más corto de forma exacta.

### Cómo está implementado (`ShortestPaths.cs`)

1. La distancia al origen es 0 y se mete a una `PriorityQueue<string, double>` con prioridad 0.
2. Se saca siempre el punto con menor distancia conocida. Si la distancia con la que salió es mayor
   que la guardada, es una entrada vieja y se ignora.
3. Para cada calle que sale de ese punto se prueba si llegar por ahí es más corto que lo conocido.
   Si lo es, se actualiza la distancia, se guarda el **predecesor** y se mete a la cola.
4. Para reconstruir el camino se sigue el diccionario de predecesores desde el destino hasta el
   origen y se invierte la lista. Eso es lo que se imprime en la línea `Camino:`.

Complejidad: O((V + E) log V) por cada ejecución.

### Tabla de distancias

No hace falta conocer la distancia entre las 100 ubicaciones, solo entre los puntos que importan:
la posición inicial más los lugares de recogida y entrega (41 puntos distintos en este caso).
Se ejecuta Dijkstra una vez desde cada uno y se guarda una tabla `distance[x, y]`. Como el grafo
es dirigido, `distance[x, y]` y `distance[y, x]` se calculan por separado. Nunca se supone que el
camino de vuelta es el de ida al revés, porque podría pasar por una calle en contravía.

Desde ese momento la heurística ya no usa el grafo: consulta la tabla, cada consulta cuesta O(1)
y por eso puede probar millones de alternativas en pocos segundos.

## 6. Parte heurística: el orden de las paradas

### Por qué no se pueden probar todas las combinaciones

Con 30 paquetes hay 60 paradas (30 recogidas y 30 entregas). Sin restricciones habría 60! órdenes
posibles, un número de 82 cifras. La regla "recoger antes de entregar" deja válida solo una de cada
dos posiciones relativas por paquete: 60! / 2^30, que todavía tiene **73 cifras**. Revisando mil
millones de rutas por segundo se tardaría muchísimo más que la edad del universo (unos 4 × 10^17
segundos).

Este problema se llama **problema de recogida y entrega** (*Pickup and Delivery Problem*). Es una
variante del agente viajero y no se conoce un algoritmo que lo resuelva de forma exacta y rápida
para tamaños grandes. Por eso se usa una **heurística**: un método que no garantiza el óptimo, pero
encuentra rutas muy buenas en poco tiempo. Es lo mismo que hacen las empresas de domicilios.

### Representación de la ruta

Internamente una ruta es una lista de paradas. La parada `2k` es la recogida del paquete `k` y la
parada `2k + 1` es su entrega. El costo de la ruta es la suma de `distance[a, b]` entre paradas
consecutivas, empezando en la posición inicial. Si dos paradas seguidas están en el mismo lugar, el
tramo cuesta 0, y por eso las tareas de un mismo punto terminan agrupadas.

### Paso 0: vecino más cercano (solo para comparar)

Estando en un punto, ir a la parada válida más cercana: la recogida de un paquete que aún no se ha
recogido, o la entrega de uno que ya se lleva. Es fácil y siempre da una ruta válida, pero es
"codicioso": deja paradas aisladas para el final y obliga a cruzar la ciudad varias veces. Da
**40.52 km**, el mismo valor que obtuvo el docente, lo que confirma que el grafo y Dijkstra
están bien.

### Paso 1: inserción más barata

La ruta se construye paquete por paquete. Para cada paquete nuevo se prueban **todas** las
posiciones posibles de su recogida (posición `i`) y de su entrega (posición `j ≥ i`, siempre
después) y se elige la combinación que menos alarga la ruta.

Insertar un punto `x` entre `a` y `b` alarga la ruta en `distance[a,x] + distance[x,b] − distance[a,b]`.
Ese cálculo es O(1), así que probar todas las posiciones de un paquete cuesta O(n²) y no hace falta
recalcular la ruta completa. A diferencia del vecino más cercano, la inserción mira la ruta entera,
no solo el siguiente paso.

### Paso 2: búsqueda local

Se repiten dos movimientos mientras alguno haga la ruta más corta:

- **Reubicar un paquete:** se sacan su recogida y su entrega y se vuelven a insertar en la mejor
  posición posible (paso 1). Corrige paquetes que quedaron mal ubicados porque se insertaron cuando
  la ruta todavía era muy distinta.
- **Mover una parada:** se saca una sola parada y se prueba en todas las demás posiciones válidas.
  Si es una recogida, debe quedar antes de su entrega; si es una entrega, después de su recogida.
  Permite ajustes finos que el movimiento anterior no ve, porque mueve la recogida sin mover la
  entrega.

Solo se acepta un cambio si la ruta **baja** de costo, así que el proceso siempre termina.

### Paso 3: destruir y reconstruir

La búsqueda local se puede quedar atascada en un "óptimo local": ningún cambio pequeño mejora,
aunque exista una ruta mejor. Para salir de ahí se sacan de 2 a 8 paquetes a la vez, se vuelven a
insertar y se pule la ruta con la búsqueda local. El cambio se queda solo si la ruta resultante es
más corta. Los paquetes que se sacan se escogen de dos formas, cada una la mitad de las veces:

- **al azar**, para explorar cambios grandes;
- **paquetes cercanos entre sí** (cuyas recogidas o entregas están cerca), para poder reorganizar
  un "barrio" completo. Esto es importante porque en un mismo punto hay varias tareas (por ejemplo,
  en `CN` se recogen los paquetes 1, 2 y 3) y moverlas de a una no sirve.

### Paso 4: reinicios con semilla fija

El resultado depende del orden en que se insertan los paquetes. Por eso los pasos 1 a 3 se repiten
**60 veces**, cada una con un orden distinto de los paquetes (80 rondas de destruir y reconstruir
por reinicio), y se queda la mejor ruta. La ruta del vecino más cercano, mejorada con la búsqueda
local, también compite. Se usa `new Random(2024)`: con la semilla fija el programa da siempre la
misma ruta, así se puede reproducir y revisar.

Con otras semillas y otros números de reinicios el resultado quedó siempre entre 30.15 y 30.46 km,
es decir, siempre en el rango del 100 %.

### Paso 5: verificación (sección 8.5)

Antes de imprimir, `IsValid(route)` revisa que cada paquete se recoja exactamente una vez en su
punto de recogida y se entregue exactamente una vez en su punto de entrega, siempre **después** de
recogerlo, y que nunca se supere la capacidad. `TotalDistance(route)` recalcula el total sumando
los tramos. El total impreso es la suma de los tramos impresos.

Además, la salida se verificó con un programa independiente que recorre cada línea `Camino:` y
comprueba que cada paso es una calle real del mapa, en su sentido permitido, y que los metros
coinciden.

### ¿Por qué esta estrategia es buena?

- **Separa la parte exacta de la aproximada.** Las distancias entre dos puntos son exactas
  (Dijkstra); solo el orden de las paradas es aproximado.
- **Respeta las reglas por construcción.** Ningún movimiento pone una entrega antes de su
  recogida, ni supera la capacidad, así que nunca se genera una ruta inválida.
- **Combina mejoras locales con cambios grandes.** La búsqueda local pule la ruta; destruir y
  reconstruir y los reinicios evitan quedarse atascado en la primera solución "buena".
- **Es casi óptima donde se puede comprobar.** En el ejemplo pequeño y en el caso de 7 paquetes
  encuentra exactamente la misma distancia que la búsqueda exacta (ver el reto 3).
- **Es rápida:** unos pocos segundos para 30 paquetes.

## 7. Ejemplo pequeño (sección 6)

La heurística encuentra la ruta óptima de 2.44 km. Si todas las calles fueran de doble sentido, lo
mejor sería ir primero a `C`, pero desde `D` no se puede volver a `C` (sería contravía), así que la
ruta empieza por `E`. En la parada 3 el domiciliario usa la calle de un solo sentido `C → D` en el
sentido permitido, y en la parada 4 entrega el paquete 1 y recoge el 3 en la calle ciega `G`.

```
Posición inicial: A
Paquetes: 3   Ubicaciones: 7   Calles: 7 (1 de un solo sentido)

1. Ir de A a E (550 m): recoger paquete 2.
      Camino: A -> B -> E
2. Ir de E a C (350 m): recoger paquete 1.
      Camino: E -> B -> C
3. Ir de C a D (200 m): entregar paquete 2.
      Camino: C -> D
4. Ir de D a G (520 m): entregar paquete 1 y recoger paquete 3.
      Camino: D -> F -> G
5. Ir de G a A (820 m): entregar paquete 3.
      Camino: G -> F -> E -> B -> A

Todos los paquetes fueron recogidos y entregados.
Recorrido total: 2.44 km

Comparación de estrategias:
  Estrategia                                        Total    Tiempo
  Vecino más cercano (sin mejoras)                2.64 km    0.02 s
  Inserción + búsqueda local + reinicios          2.44 km    0.03 s
  Exacta (backtracking con poda)                  2.44 km    0.02 s

La ruta también se guardó en route.txt
```

## 8. Salida completa con `city.txt`, `packages.txt` y posición inicial `D`

```
Posición inicial: D
Paquetes: 30   Ubicaciones: 100   Calles: 142 (30 de un solo sentido)

 1. En D: recoger paquete 18.
 2. Ir de D a BE (620 m): recoger paquete 7.
       Camino: D -> BT -> BE
 3. Ir de BE a X (490 m): recoger paquete 12.
       Camino: BE -> E -> X
 4. Ir de X a BU (560 m): recoger paquetes 8 y 28.
       Camino: X -> B -> BU
 5. Ir de BU a CN (430 m): recoger paquetes 1, 2 y 3.
       Camino: BU -> CN
 6. Ir de CN a AM (780 m): recoger paquete 30.
       Camino: CN -> BU -> AM
 7. Ir de AM a AX (270 m): recoger paquete 17.
       Camino: AM -> AK -> AX
 8. Ir de AX a BS (420 m): recoger paquete 25.
       Camino: AX -> AQ -> BS
 9. Ir de BS a CH (460 m): recoger paquete 10.
       Camino: BS -> CT -> CJ -> CH
10. Ir de CH a CS (770 m): recoger paquete 19.
       Camino: CH -> CJ -> CT -> BS -> CS
11. Ir de CS a AP (770 m): recoger paquete 5.
       Camino: CS -> AE -> AP
12. Ir de AP a AT (350 m): recoger paquete 27.
       Camino: AP -> AT
13. Ir de AT a AQ (200 m): recoger paquete 9.
       Camino: AT -> AQ
14. Ir de AQ a AB (1270 m): recoger paquete 4.
       Camino: AQ -> AX -> F -> BV -> AB
15. Ir de AB a BV (470 m): entregar paquete 19.
       Camino: AB -> BV
16. Ir de BV a BW (1890 m): entregar paquete 30.
       Camino: BV -> F -> AX -> S -> K -> N -> BW
17. Ir de BW a CL (270 m): recoger paquete 14.
       Camino: BW -> CL
18. Ir de CL a R (360 m): recoger paquetes 6 y 21.
       Camino: CL -> R
19. Ir de R a BN (810 m): entregar paquete 7.
       Camino: R -> CL -> BN
20. Ir de BN a AI (1130 m): recoger paquete 24.
       Camino: BN -> Y -> AV -> CG -> AI
21. Ir de AI a AO (170 m): entregar paquete 3 y recoger paquete 11.
       Camino: AI -> AO
22. Ir de AO a BM (720 m): entregar paquetes 2 y 10.
       Camino: AO -> AI -> AS -> BM
23. Ir de BM a BI (1750 m): recoger paquete 13.
       Camino: BM -> AS -> BH -> BL -> CO -> BI
24. Ir de BI a Q (1380 m): recoger paquetes 22 y 29.
       Camino: BI -> CO -> AZ -> V -> O -> BY -> Q
25. Ir de Q a AA (1450 m): entregar paquete 12.
       Camino: Q -> BJ -> CI -> Z -> AA
26. Ir de AA a CP (1030 m): entregar paquete 9.
       Camino: AA -> Z -> CA -> BT -> CP
27. Ir de CP a AD (670 m): entregar paquetes 5 y 13.
       Camino: CP -> BT -> P -> CB -> AD
28. Ir de AD a BB (430 m): recoger paquete 16.
       Camino: AD -> AR -> BB
29. Ir de BB a AJ (400 m): entregar paquete 29 y recoger paquetes 23 y 26.
       Camino: BB -> AJ
30. Ir de AJ a AR (550 m): entregar paquete 8 y recoger paquete 20.
       Camino: AJ -> BB -> AR
31. Ir de AR a AC (1480 m): entregar paquete 17.
       Camino: AR -> AD -> CB -> P -> BT -> D -> AC
32. Ir de AC a CD (130 m): entregar paquete 25.
       Camino: AC -> CD
33. Ir de CD a BY (810 m): entregar paquete 16.
       Camino: CD -> BA -> BG -> BY
34. Ir de BY a BF (1170 m): entregar paquetes 18 y 23.
       Camino: BY -> O -> I -> BG -> BA -> AG -> BF
35. Ir de BF a BE (710 m): entregar paquete 21.
       Camino: BF -> X -> E -> BE
36. Ir de BE a T (440 m): entregar paquetes 24 y 27.
       Camino: BE -> T
37. Ir de T a CV (820 m): entregar paquete 28.
       Camino: T -> CF -> W -> CV
38. Ir de CV a CU (540 m): recoger paquete 15.
       Camino: CV -> BX -> CU
39. Ir de CU a M (1060 m): entregar paquete 1.
       Camino: CU -> CV -> W -> CM -> M
40. Ir de M a AE (430 m): entregar paquete 26.
       Camino: M -> CM -> AE
41. Ir de AE a AP (370 m): entregar paquetes 11 y 22.
       Camino: AE -> AP
42. Ir de AP a AT (350 m): entregar paquetes 14 y 15.
       Camino: AP -> AT
43. Ir de AT a AQ (200 m): entregar paquete 6.
       Camino: AT -> AQ
44. Ir de AQ a CT (350 m): entregar paquete 4.
       Camino: AQ -> BS -> CT
45. Ir de CT a CR (420 m): entregar paquete 20.
       Camino: CT -> CR

Todos los paquetes fueron recogidos y entregados.
Recorrido total: 30.15 km

Comparación de estrategias:
  Estrategia                                        Total    Tiempo
  Vecino más cercano (sin mejoras)               40.52 km    0.02 s
  Inserción + búsqueda local + reinicios         30.15 km    6.94 s

La ruta también se guardó en route.txt
```

Cómo leer la salida:

- La parada 1 no tiene desplazamiento porque el paquete 18 se recoge en `D`, la posición inicial.
- Cuando en un punto hay varias tareas se agrupan en una sola parada, primero las entregas y luego
  las recogidas (por ejemplo, *"entregar paquetes 14 y 15 y recoger paquete 27"*).
- Los puntos por los que solo se pasa aparecen únicamente en la línea `Camino:`.
- El total está en kilómetros con dos decimales y es la suma de los tramos.

## 9. Retos adicionales

### Reto 1: capacidad limitada

La capacidad es el cuarto argumento (`dotnet run -- city.txt packages.txt D 5`). La heurística
cuenta cuántos paquetes lleva la moto después de cada parada. Al insertar un paquete solo se
aceptan posiciones donde, entre la recogida y la entrega, la carga no supere la capacidad. El
vecino más cercano solo recoge si hay espacio, y "mover una parada" descarta los cambios que la
superan. Siempre existe una posición válida: al final de la ruta, recoger y entregar enseguida.

Con capacidad 5 el recorrido sube de 30.15 a **39.83 km**: sin límite la ruta llega a llevar 19
paquetes a la vez, y con 5 el domiciliario tiene que ir entregando antes de recoger más.

### Reto 2: regreso a la base

Con `--regreso` el costo de la ruta incluye volver de la última parada a la posición inicial, y
todos los cálculos de inserción y de movimientos tienen en cuenta ese último tramo. La salida
agrega una línea final de regreso:

```
44. Regresar de CP a D (460 m).
       Camino: CP -> BT -> D

Todos los paquetes fueron recogidos y entregados.
Recorrido total: 31.93 km

```

Recorrido: **31.93 km**, frente a 30.15 km sin regreso. La diferencia es de solo 1.78 km, porque
el programa reorganiza la ruta para terminar cerca de `D`. No es simplemente "la misma ruta más el
regreso": la ruta sin regreso termina en `CR`, y volver desde ahí son 2450 m más: 32.60 km en total. Reorganizando la ruta se ahorran 0.67 km frente a esa opción.

### Reto 3: solución exacta para casos pequeños

`PlanExact()` prueba todas las órdenes válidas con **recursión y backtracking**. En cada paso
intenta recoger un paquete pendiente (si cabe) o entregar uno que lleva. La **poda** corta una rama
en cuanto su distancia parcial ya alcanza la mejor ruta completa encontrada. Para que la poda corte
desde el principio, el mejor valor inicial es el de la heurística. Solo se permite hasta 8 paquetes
y el programa la ejecuta automáticamente cuando el archivo tiene 8 paquetes o menos.

`packages_7.txt` tiene los primeros 7 paquetes del taller sobre el mapa real:

```
Comparación de estrategias:
  Estrategia                                        Total    Tiempo
  Vecino más cercano (sin mejoras)               15.42 km    0.02 s
  Inserción + búsqueda local + reinicios         15.08 km    0.18 s
  Exacta (backtracking con poda)                 15.08 km    0.74 s
```

La heurística da exactamente el óptimo. También coincide en el ejemplo pequeño (2.44 km) y en
`packages_7.txt` con capacidad 2 y regreso (20.03 km).

### Reto 4: comparar estrategias

Al final de cada ejecución se imprime una tabla con el total y el tiempo (`Stopwatch`) de cada
estrategia. En el caso del taller la heurística mejorada recorre **10.37 km menos** que el vecino
más cercano (−25.6 %).

### Reto 5: exportar la ruta

Cada ejecución escribe `route.txt` con una tarea por línea, en formato
`order,location,action,package,meters`. `meters` es la distancia recorrida para llegar a esa tarea
(0 si es otra tarea en el mismo punto). Con `--regreso` se agrega una última línea `Return`.

```
# order,location,action,package,meters
1,D,Pickup,18,0
2,BE,Pickup,7,620
3,X,Pickup,12,490
...
```

## 10. Resumen de cumplimiento

| Criterio | Dónde se cumple |
|----------|-----------------|
| Lectura de archivos planos y validaciones (20 %) | `FlatFile`, `CityFile`, `PackageFile`, `RoutePlanner.ValidateReachability`; sección 4 |
| Grafo y Dijkstra (20 %) | `Graph<string>` dirigido con lista de adyacencia; `ShortestPaths` con `PriorityQueue` y reconstrucción del camino |
| Ruta válida (20 %) | `IsValid`, `TotalDistance`; ejemplo pequeño = 2.44 km; verificación independiente |
| Calidad de la ruta (20 %) | 30.15 km (≤ 32.00 km = 100 %, y menor que los 30.38 km del docente) |
| Salida y README (10 %) | Formato de la sección 5; este documento |
| Código (10 %) | Un archivo por clase en `Backend`, `Program.cs` delgado, commits descriptivos |
