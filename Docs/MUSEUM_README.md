# Віртуальний музей — етап 1: експозиція, гід, сцена

Сцена: `Assets/Museum/Scenes/MuseumScene.unity` (перша в Build Settings).
Сцена повністю генерується кодом: **Virtual Museum → Build Museum Scene**.

## Що реалізовано

### 1. Інтерактивні експонати (11 шт., вимога — ≥ 5)
| Зала | Експонат | Тип взаємодії |
|---|---|---|
| Зала мистецтва | «Мона Ліза», «Зоряна ніч», «Велика хвиля в Канаґаві», «Дівчина з перловою сережкою», «Дев’ятий вал», «Місячна ніч на Дніпрі» | вибір променем → панель + розповідь гіда |
| Зала мистецтва | Голова Давида (Мікеланджело) | вибір → поворотний столик (огляд з усіх боків) |
| Лицарська зала | Латний обладунок | вибір → поворотний столик |
| Лицарська зала | Меч, щит, спис | можна взяти в руки (`XRGrabInteractable`), повертаються на постамент |

Кожен експонат (`Exhibit`) має дані (`ExhibitData`: автор, дата, техніка, розміри, опис, факти, ключові слова),
підсвітку при наведенні/виборі (`ExhibitHighlight`: світіння, кільце/ореол, підсилення прожектора),
звук наведення/вибору (`FeedbackAudio`), етикетку та World Space панель (`ExhibitInfoPanel`) з мініатюрою.

### 2. Мультимедійний помічник — Робо-гід (7 анімацій, вимога — ≥ 3)
`Assets/Museum/Animations/Guide/GuideAnimator.controller`:

| Стан | Коли | Параметр |
|---|---|---|
| Idle | очікування, ширяння в повітрі | — |
| Wave | привітання користувача | trigger `Wave` |
| Fly | переліт до експоната (NavMeshAgent) | bool `Flying` |
| Point | вказівка на експонат | trigger `Point` |
| Talk | розповідь (репліка з ефектом друку + «голос») | bool `Talking` |
| Listen | прослуховування голосового запиту (для наступного етапу) | bool `Listening` |
| Confused | нерозпізнаний запит | trigger `Confused` |

Колір лінзи змінюється відповідно до стану (блакитний / зелений — слухає / бурштиновий — не зрозумів).
API для голосового асистента: `MuseumGuide.Say / PresentExhibit / Narrate / SetListening / ShowConfused / GoHome / StopAll`.
Демонстрація: пульт у лобі або клавіші **1–7, 0** у Play Mode.

### 3. Освітлення, матеріали, камера
* **Освітлення:** спрямоване «денне» світло з м’якими тінями крізь світлові ліхтарі стелі; окремий прожектор на кожен експонат
  (+ контровий для скульптур); заповнювальні точкові джерела в кожному приміщенні; смолоскипи з мерехтінням;
  трикольорове навколишнє освітлення; 3 коробкові проби відбиття з паралаксом (запечені).
* **Матеріали (URP Lit):** процедурні безшовні текстури з картами нормалей — мармурова «шахова» підлога, дубовий паркет,
  кам’яна кладка, штукатурка, тканина, геральдичні прапори; PBR-матеріали експонатів (base color, normal, occlusion).
* **Постобробка:** Bloom, Neutral Tonemapping, Color Adjustments, White Balance (HDR увімкнено для ПК-профілю якості).
* **Камера:** XR Origin з шаблону (Hands Variant), near 0.03 / far 60, post-processing, MSAA 4×.
* Підлогу й стіни розбито на сегменти ≤ 3 м — обмеження Forward-рендерингу URP (4 додаткові джерела на об’єкт).

## Структура
```
Assets/Museum/
  Scripts/      Core (ExhibitData, MuseumRegistry) · Exhibits · Guide · UI · Feedback
  Editor/       збирач сцени, генератори текстур/звуків/анімацій, smoke-тест
  Models/       сконвертовані моделі (Tools/Blender/convert_models.py)
  Data/Exhibits ExhibitData-асети · Prefabs · Materials · Animations · Audio · Textures
Docs/Screenshots  рендери сцени та аркуш поз гіда
```

## Перевірка
* **Virtual Museum → Run Smoke Test** — Play Mode-тест (40 перевірок): привітання, вибір експоната, переліт гіда,
  вказівка, розповідь, «нерозуміння», слухання, скасування, досяжність усіх експонатів. Звіт: `Docs/smoke_test_report.txt`.
* **Virtual Museum → Render Preview Screenshots** — оновлює `Docs/Screenshots`.

Batch-збірка (Unity має бути закритий):
```
Unity.exe -batchmode -projectPath . -executeMethod VirtualMuseum.EditorTools.MuseumSceneBuilder.BuildBatch -museumScreens -logFile build.log
```

Зображення картин — Wikimedia Commons, суспільне надбання (`Assets/Museum/Textures/Paintings/CREDITS.txt`).
