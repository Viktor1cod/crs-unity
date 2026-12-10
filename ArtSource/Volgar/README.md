# Volgar Seven и Taiga

Две игровые 3D-модели по изображениям `Assets/Resources/Cars/volgar_seven.png` и `volgar_taiga.png`.
Seven — мятный четырёхдверный седан с отдельным багажником. Taiga — серый трёхдверный внедорожник с круглой оптикой.
Задняя часть восстановлена предположительно, поскольку исходные изображения показывают один ракурс.

## Воспроизведение

Blender 4.5, запуск из корня репозитория:

```sh
blender -b --python ArtSource/Volgar/build_volgar.py -- Seven Builds/VolgarReady
blender -b --python ArtSource/Volgar/build_volgar.py -- Taiga Builds/VolgarReady
blender -b --python ArtSource/Grizzly/export_unity.py -- Builds/VolgarUnity ArtSource/Volgar/Seven.blend Seven
blender -b --python ArtSource/Grizzly/export_unity.py -- Builds/VolgarUnity ArtSource/Volgar/Taiga.blend Taiga
Unity -batchmode -nographics -quit -projectPath "$PWD" -executeMethod CRS.Editor.GrizzlyImport.BuildVolgar
```

При изменении генератора сначала скопировать новые `.blend` из `Builds/VolgarReady` в эту папку.
Генератор использует общие материалы, студию и колёсную геометрию из исходника Grizzly.
Экспортёр запекает материалы в атлас и сохраняет корпус и четыре независимых колеса.
Готовые Unity prefab, mesh и текстуры коммитятся: Blender при сборке игры не нужен.

## В игре

Купить машину соответствующей модели и выбрать её для поездки в гараже.
Идентификаторы: `volgar_seven` и `volgar_taiga`. Стартовым автомобилем остаётся Grizzly.
Колёса вращаются по пройденному расстоянию с учётом радиуса конкретной модели;
передние колёса поворачиваются, кузов реагирует на разгон, торможение и поворот.

Проверка всех трёх моделей: `-batchmode -executeMethod CRS.Editor.GrizzlyDriveCheck.Run`.
Она проверяет выбор автомобиля, движение, руление, вращение колёс, остановку и возврат к стартовой машине.
