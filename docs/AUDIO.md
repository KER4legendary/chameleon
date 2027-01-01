# Звуки окружения и вызов 112 в Camp

Все шесть записей ниже опубликованы на условиях [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/). Их можно изменять и включать в коммерческую игру. Указание авторства по CC0 добровольно.

| Место | Запись и автор | Исходный файл | Файл в `Assets/_Project/Audio` |
|---|---|---|---|
| Лес | [Ambient Bird Sounds](https://opengameart.org/content/ambient-bird-sounds) — isaiah658 | [birds-isaiah658_0.ogg](https://opengameart.org/sites/default/files/birds-isaiah658_0.ogg) | `ForestBirds.ogg` |
| Костёр | [Fire Crackling](https://opengameart.org/content/fire-crackling) — AntumDeluge | [fire-1.wav](https://opengameart.org/sites/default/files/fire-1.wav) | `Fireplace.ogg` |
| Шахта | [Dripping water loop](https://opengameart.org/content/dripping-water-loop) — Independent.nu, загрузил qubodup | [atmosbasement.mp3_.flac](https://opengameart.org/sites/default/files/atmosbasement.mp3_.flac) | `MineDrops.ogg` |
| Трубка | [SFX Player Action: Phone Pick Up](https://freesound.org/people/trullilulli/sounds/422651/) — trullilulli | [422651_6227951-hq.mp3](https://cdn.freesound.org/previews/422/422651_6227951-hq.mp3) | `Siren.wav` |
| Клавиши | [cell phone dial 0-9_bip.wav](https://freesound.org/people/iggy1345/sounds/76927/) — iggy1345 | [76927_1045209-hq.mp3](https://cdn.freesound.org/previews/76/76927_1045209-hq.mp3) | `Siren.wav` |
| Полицейская машина | [MISC_Police_Siren_In_Stop_Officer_001.wav](https://freesound.org/people/conleec/sounds/159755/) — conleec | [159755_221578-hq.mp3](https://cdn.freesound.org/previews/159/159755_221578-hq.mp3) | `Siren.wav` |

## Звучание и настройка

`CampSound` запускает стереофон леса во время раунда. У костра и шахты слышны пространственные моноисточники. В `Configs/Round.asset` параметры `BirdsVolume`, `FireVolume` и `DropsVolume` управляют громкостью. Радиусы `FireRange` и `DropsRange` равны 13 и 11 м. Музыка лагеря регулируется отдельно.

Декоративные мухи бесшумны. `FlyHunt` и `FlyVisual` управляют только их движением и видимостью.

После успешного вызова полиции `CampSound` один раз воспроизводит `Siren.wav`. Слышно снятие трубки, три нажатия 1–1–2 и приближение патрульной машины. В монтаж вошла часть записи машины с 10,32 до 13,86 с, до начала речи. По мере приближения машины громкость плавно снижается, чтобы компенсировать рост уровня в записи. Файл длится 4,555 с, моно, 24 кГц.

## Повторная подготовка записей

Для окружения скачайте первые три файла из столбца «Исходный файл», для вызова 112 — последние три. Сохраните имена файлов и из корня проекта запустите нужную команду. Нужны Python, NumPy и FFmpeg с libvorbis.

```sh
python -B art-src/map/unity/ambience.py /path/to/recordings
python -B art-src/map/unity/police_call.py /path/to/recordings
```

`ambience.py` приводит частоту к 48 кГц, сводит концы записи с плавным переходом и ограничивает пики перед записью Ogg Vorbis. Для короткого треска дров совмещены два слоя с разной скоростью воспроизведения. `police_call.py` отдельно собирает вызов из записей Freesound. Обычная генерация карты использует готовые файлы.
