# Враги SpellMineVoxel

Памятка для разработки и настройки в Unity 6000.5.6f1. Этот файл лежит в `Assets/Enemies`. Ссылки на исходники открываются относительно него. Вся логика врагов использует пространство имён `SpellMineVoxel.Enemies`, навигация находится в `SpellMineVoxel.Enemies.Navigation`.

[Настройки](#с-чего-начать) · [Сравнение с источниками](#что-изменилось-и-почему) · [Появление](#появление-и-поведение) · [Поведение](#управление-одним-врагом) · [Навигация](#навигация-в-разрушаемой-шахте) · [Бой](#боевые-классы) · [Фаербол](#как-бомба-использует-фаербол) · [Интеграция](#связи-с-существующим-проектом) · [Проверки](#проверки-и-диагностика)

## С чего начать

Откройте [SampleScene](../Game/Scenes/SampleScene.unity), выберите корневой объект `EnemyEncounter` и нажмите Play. Добудьте 100 блоков и спуститесь в первый зал. Охрана занимает свободные площадки в 15–96 м, в том числе этажом ниже. Оглядывайтесь в залах и на спусках. Стражи замечают игрока на своём этаже с 26 м при прямой видимости. Рядом с верстаком клавиша **E** останавливает бой на время покупок. **Esc** закрывает мастерскую. Следующее нажатие **Esc** открывает паузу.

| Что менять | Где | Текущие значения |
|---|---|---|
| Частота | `SampleScene → EnemyEncounter` | Базовый интервал 10 с (`spawnInterval`). На поверхности враги не появляются. На этажах 1–4 множители частоты равны 0,5, 1, 2 и 3 (`floorMultipliers`), затем каждый этаж добавляет 1 (`extraPerFloor`) до предела ×5 (`maximumRate`). Повтор поиска через 1 с (`spawnRetryDelay`). |
| Число врагов | Там же | За каждые 100 добытых блоков (`miningStep`) лимит пересчитывается линейно между точками (0, 0), (100, 2), (10 000, 100), (1 000 000, 1000) с округлением вниз. У `limitMilestones` X задаёт добычу за сессию, Y — лимит. Общий предел задаёт `maximumEnemies`. |
| Обзор и расстояния от ног игрока | Там же | `playerCamera` задаёт поле зрения. Спавн на 15–96 м (`minimumRadius`, `maximumRadius`). Исчезновение через 8 с (`despawnDelay`) за пределами 128 м (`despawnRadius`) или вне обзора дальше 105 м (`offscreenDespawnRadius`) |
| Очерёдность | Там же, массив `spawnOrder` | [Swordsman](Prefabs/Swordsman.prefab) → [Bomber](Prefabs/Bomber.prefab) → [Archer](Prefabs/Archer.prefab) |
| Поиск земли и укрытия | Там же, `worldMask` | Слой Default. Отдельный слой Enemy с номером 12 задан в [TagManager.asset](../../ProjectSettings/TagManager.asset) |
| Скорость, запас HP, атака и прыжки | [Definitions](Definitions/) | Правьте соответствующий файл типа врага в Inspector |
| Внешний вид и звук | [Models](Models/), [Materials](Materials/), [Audio](Audio/), [Prefabs](Prefabs/) | Меши Crypt в масштабе 1,5, палитра, оружие, звуки присутствия, атак и запала |
| Код и проверки | [Runtime](Runtime/), [Editor](Editor/) | Игровой код отделён от проверок, которые запускаются только в редакторе |

Изменять значения существующего объекта нужно в Inspector сцены. Начальные значения в файле C# применяются к новым компонентам. Для смены лимита по умолчанию в будущих сценах обновите и поле `maximumEnemies` в [EnemyEncounter.cs](Runtime/EnemyEncounter.cs). При смене базового баланса проверьте ожидания тестов.

| Параметр | [Мечник](Definitions/Swordsman.asset) | [Бомба](Definitions/Bomber.asset) | [Лучник](Definitions/Archer.asset) |
|---|---:|---:|---:|
| `health`, HP | 3 | 1 | 2 |
| `moveSpeed`, м/с | 3,5 | 5,8 | 3 |
| `attackRange`, м | 1,8 | 2,2 до начала запала | 14 |
| `damage`, HP | 9 | 26 | 6 |
| `attackInterval`, с | 1,35 | одноразовая атака | 2,4 |
| Особенности | замах перед ударом | `bomberFuseSeconds` 0,9 с, `bomberBlastRadius` 3,5 м, `bomberTerrainRadius` 3 м | `projectileSpeed` 18 м/с, `arrowSpreadDegrees` 3° |

Один взрыв фаербола игрока снимает 1 HP с каждого задетого врага. Для спасения от бомбы достаточно одного попадания до окончания запала. Другие варианты — уйти за радиус подрыва или за сплошную преграду. Если бомба уже начала отсчёт, она останется на месте и взорвётся даже после ухода игрока.

### Получение урона и смерть

При попадании враг на 0,24 с отклоняется от точки удара. Убитый враг сразу освобождает место в группе. Модель падает в сторону от удара, уменьшается и исчезает через 1,08 с игрового времени. Убитый до подрыва бомбардир гасит запал. При штатном подрыве за звук и частицы отвечает фаербол.

Игрок получает урон и от своих фаерболов. В [FireBall.prefab](../Game/Prefabs/Spells/FireBall.prefab) поле `ExplosionDestroyed.maximumSelfDamage` задаёт максимум в 20 HP. Расстояние измеряется от взрыва до ближайшей точки коллайдера игрока. На половине радиуса игрок теряет 10 HP, за пределами радиуса — 0 HP. Маска `selfDamageCover` определяет слои укрытия. Проверка выполняется до вырезания блоков.

На объекте `Player` в [SampleScene](../Game/Scenes/SampleScene.unity) компонент `PlayerCombat` управляет камерой, звуками и временем гибели. При попадании камера отклоняется на 0,28 с, а края экрана краснеют. При нулевом HP камера опускается, экран темнеет, управление блокируется до конца забега. После анимации `deathDuration` (1,2 с) открывается экран «Экспедиция провалена». Игра ждёт нажатия «Начать новый забег». `OnBlast` добавляет к затухающей за 0,28 с тряске импульс `r / (r + 4) × (1 − d / (10 + 2r))`, где `r` — радиус взрыва, `d` — расстояние до игрока. За пределами `10 + 2r` импульс равен нулю. Суммарная сила ограничена единицей.

Временные звуки можно заменить ссылками на другие клипы. У врагов это `EnemyAudioCue.hitClip` и `deathClip` в префабах, у игрока — `PlayerCombat.hurtSound` и `deathSound` в сцене. Исходные файлы лежат в [Audio](Audio/).

## Модели Crypt

Готовые персонажи находятся в [Prefabs](Prefabs/). В [Models/Source~](Models/Source~/) сохранены исходные GLB из архива `SpellMineVoxel-Crypt.zip` для редактирования в Blender. Папку с суффиксом `~` открывайте через проводник. В игре используются подготовленные меши Unity `.asset` из [Models](Models/). Изменения в GLB нужно переносить в меши отдельно.

| Исходная модель | Состав префаба |
|---|---|
| [Swordsman.glb](Models/Source~/Swordsman.glb) | Мёртвый воин. Под `VisualRoot` находятся тело, ноги и меш меча `VisualRoot/WeaponPivot/Sword_01`. |
| [Archer.glb](Models/Source~/Archer.glb) | Призрачный лучник. Колчан входит в `ArcherBody`. Обе части савана используют меш `ArcherBoot`. Корпус, саван и лук `Bow_Yew` движутся вместе под `HoverRoot`. Точка выпуска стрелы находится в `HoverRoot/WeaponPivot/Bow_01/ArrowLaunchPoint`. |
| [Arrow_Yew.glb](Models/Source~/Arrow_Yew.glb) | В [Arrow.prefab](Prefabs/Arrow.prefab) визуальная модель повёрнута из локальной оси +Y вдоль направления полёта +Z. Наконечник совпадает с точкой проверки столкновений. |
| [Bomber.glb](Models/Source~/Bomber.glb) | Корпус с черепом `BomberBody`, ноги `BomberBoot` и огонёк `Ember`. Огонёк отображает вложенный фаербол. |

[Stone.asset](Materials/Stone.asset) хранит 64 цвета палитры Resurrect 64, [Glow.asset](Materials/Glow.asset) задаёт свечение отдельных деталей. Обе текстуры используют точечную фильтрацию без mip-уровней. Масштаб 1,5 установлен на `VisualRoot` мечника и бомбы и на `HoverRoot` лучника. Игровая капсула осталась шириной 0,7 м и высотой 1,8 м для прохода по существующим тоннелям.

## Что изменилось и почему

Скрипты, ресурсы и проверки собраны в `Assets/Enemies`. Папка `Assets/Game/Enemies` стала корнем модуля, `Assets/Scripts/Enemies` переехала в `Runtime`, а `Assets/Editor/Enemies` — в `Editor`. Сохранены файлы `.meta` и связи по GUID. Сцену, игрока, общий фаербол и настройки слоёв используют и другие системы, поэтому они остались по исходным путям. Граница модуля проходит по папке и пространству имён. Для переноса в другую игру потребуются перечисленные ниже зависимости.

| С чем сверяли | Что применено в проекте | Решение и границы |
|---|---|---|
| [Unity, состояния и сигналы атаки](https://unity.com/blog/how-enemy-ai-works-video-games) | `EnemyAgent` выбирает погоню или атаку. Игрок видит замах или запал. | Пока враг активен, он знает позицию игрока независимо от расстояния, препятствий и направления взгляда. Бомба проверяет запал каждый физический шаг, чтобы не ждать следующего решения ИИ. |
| [Unity, разделение настроек и логики](https://unity.com/how-to/separate-game-data-logic-scriptable-objects) | `EnemyDefinition` хранит общие параметры типа. Текущее HP, путь и время подрыва принадлежат конкретному врагу. | Изменение здоровья одного экземпляра не затрагивает остальные. |
| [Unity Learn, фабрика](https://learn.unity.com/tutorial/65e0df08edbc2a2447bf0b98?version=6.0) и [Unity, шаблон Strategy](https://unity.com/blog/game-programming-patterns-update-ebook) | `EnemyFactory` связывает префаб с реализацией `IEnemyAttack`. | Атаки разделены. У бомбы индивидуальный таймер. Для нового вида атаки всё ещё потребуется изменить `EnemyKind` и `EnemyFactory.Bind`. |
| [Red Blob Games, поиск пути A*](https://www.redblobgames.com/pathfinding/a-star/introduction.html) | `PathSearch` ищет последовательность переходов. `PhysicsNavigationWorld` проверяет геометрию, `EnemyAgent` движется по точкам. | После разрушения блоков возможна потеря опоры. Переходы проверяются повторно. Видимость в точке появления сама по себе не гарантирует проходимость маршрута. |
| [Unity, повторное использование объектов](https://docs.unity.com/en-us/engine/6000.0/manual/analysis/performance-memory/managed-memory/optimizing-code-managed-memory/reusable-code) | `EnemyProjectilePool` возвращает стрелы после попадания или истечения времени полёта. Поиск повторно использует узлы. | Враги создаются через `Instantiate` по одному. |
| [Unity, вложенные префабы](https://docs.unity3d.com/6000.5/Documentation/Manual/NestedPrefabs.html) и [локальные изменения компонентов](https://docs.unity3d.com/6000.5/Documentation/Manual/PrefabInstanceOverrides.html) | Огонёк бомбы связан с исходным `FireBall.prefab`. | Эффекты и метод подрыва общие. Меш, материал и особые параметры бомбы переопределены локально. |

## Карта игрового кода

Путь каждого файла ниже начинается от `Assets/Enemies`. В скобках после имени класса перечислены связанные типы из того же файла. Конструкторы задают зависимости экземпляра.

### Появление и поведение

| Файл и типы | Методы и ответственность |
|---|---|
| [Runtime/EnemyDefinition.cs](Runtime/EnemyDefinition.cs) — `EnemyDefinition`, `EnemyKind` | `ScriptableObject` без методов хранит параметры типа. `EnemyKind` выбирает Swordsman, Archer или Bomber. Порядок значений важен для сериализованных настроек. |
| [Runtime/EnemyEncounter.cs](Runtime/EnemyEncounter.cs) — `EnemyEncounter` | `Awake` подключает игрока, камеру, навигацию, планировщик, фабрику и пул стрел. `Start` регистрирует расставленных в сцене врагов. `LateUpdate` после обновления камеры проверяет отсчёт исчезновения, лимит и интервал появления. При гибели игрока `Factory.Clear` удаляет врагов и стрелы. |
| [Runtime/Spawning/EnemySpawnPlanner.cs](Runtime/Spawning/EnemySpawnPlanner.cs) — `EnemySpawnPlanner` | `TryFind` перебирает угловые пробы и клетки вдоль осей тоннеля. `TryColumn` проверяет высоту, опору, расстояние и свободную капсулу. Для скрытой за породой точки планировщик проверяет достижимость ограниченным поиском пути. |
| [Runtime/Spawning/EnemyPlayerView.cs](Runtime/Spawning/EnemyPlayerView.cs) — `EnemyPlayerView` | `Capture` сохраняет плоскости обзора камеры. `Intersects` проверяет общий объём модели вместе с оружием для спавна и отсчёта исчезновения. |
| [Runtime/EnemyFactory.cs](Runtime/EnemyFactory.cs) — `EnemyFactory` | `Spawn` создаёт префаб лицом к игроку. `Bind` выбирает атаку и регистрирует врага с учётом лимита. `Unregister` освобождает место после смерти. `RemoveExpired` задаёт или сбрасывает индивидуальный срок исчезновения и отзывает стрелы удаляемого врага. `Clear` удаляет врагов и активные стрелы. |

Время отсчитывается по игровым часам. Если площадка не найдена, следующая попытка произойдёт через секунду с тем же типом врага. Лимит включает автоматический спавн, врагов из сцены и прямые вызовы фабрики. Срок исчезновения сбрасывается, если враг снова входит в обзор в пределах 128 м или подходит на расстояние до 105 м.

На первом этаже могут стоять два стража (`firstFloorLimit`), на каждом следующем на одного больше, до 12 (`guardsPerFloor`). Каждые 5 с (`lowerFloorInterval`) планировщик отдельно ищет опору на следующем этаже. Для него выделено до трёх мест (`lowerFloorGuards`) в пределах половины лимита добычи. Если нет загруженной площадки, попытка повторится позже. Номер этажа задаёт глубина в `CaveSpawn.Floor`.

`TryFindGuard` проверяет 48 колонок по кругу, перепад высоты, опору, свободное место и поле зрения. Посты разделены минимум 10 м (`guardSpacing`). После гибели стража или взрыва бомбы новые посты на этом этаже в радиусе 38 м (`clearedRadius`) от исходного поста и игрока запрещены на 90 игровых секунд (`respawnDelay`). Уход и возвращение сохраняют задержку, удаление вдали её не запускает.

### Управление одним врагом

В [Runtime/EnemyAgent.cs](Runtime/EnemyAgent.cs) находятся `EnemyAgent` и перечисление `EnemyState`. Возможные состояния — `Guard` (охрана), `Chase` (погоня) и `Attack` (атака). На посту враг проверяет видимость игрока на своём этаже каждые 0,35 с в пределах `alertRadius`. На расстоянии более полутора радиусов или при выходе игрока на поверхность он останавливается. Служба пути проверяет опору под ногами игрока, в том числе во время левитации. При свободном подходе враг движется прямо. Укрытие заставляет его искать обход.

Стены блокируют атаки. При поиске обхода враг может начинать движение по доступной части маршрута. Текущая опора проверяется каждый физический шаг. При заторе движущийся враг пробует сделать короткий шаг в сторону.

| Методы | Что происходит |
|---|---|
| `Initialize` | Связывает цель, стратегию атаки, здоровье, контроллер движения и службу пути. Запускает погоню. |
| `FixedUpdate`, `Think`, `AdvanceToward` | Физический шаг обрабатывает запал, прыжок, момент атаки и движение. `Think` проверяет атаку и прямой подход, при необходимости запрашивая путь. `AdvanceToward` проверяет опору и пытается объехать затор. |
| `BeginAttack`, `HoldPositionForAttack` | Первый запускает замах или выстрел с перезарядкой. Второй останавливает мечника или бомбу для атаки и отменяет движение по маршруту. |
| `ArcherHoldsPosition` | Лучник движется между выстрелами. При открытой линии огня он останавливается примерно в 2,8 м от игрока. Если укрытие мешает стрелять, лучник продолжает погоню. |
| `StepPathSearch`, `AcceptCandidateRoute` | Выполняют шаг A* и присоединяют подходящий маршрут к текущему положению без пропуска обязательного прыжка. |
| `MoveWithGravity`, `Face` | Перемещают `CharacterController` с вертикальной скоростью и поворачивают врага. |
| `CancelRoute`, `OnDisable` | Убирают запрос пути, сбрасывают маршрут, прыжок, замах и запал. |
| `Despawn`, `NotifyRemoved`, `OnDestroy` | Деактивируют врага, уведомляют фабрику и освобождают подписки. |
| `OnDrawGizmosSelected` | Рисует в Scene View радиус атаки и оставшиеся точки пути. |

### Навигация в разрушаемой шахте

| Файл и типы | Методы и ответственность |
|---|---|
| [Runtime/Navigation/EnemyPathService.cs](Runtime/Navigation/EnemyPathService.cs) — `EnemyPathService` | `GetPursuitDestination` вычисляет и кеширует опору под игроком. `Request` и `Cancel` ведут очередь. `Update` даёт каждому запросу один шаг поиска и переносит незавершённые запросы в конец. |
| [Runtime/Navigation/INavigationWorld.cs](Runtime/Navigation/INavigationWorld.cs) — `INavigationWorld` | Интерфейс `TryGround` и `CanTraverse` определяет, где можно стоять и как переходить между опорами. Позиции обозначают ноги персонажа. |
| [Runtime/Navigation/PhysicsNavigationWorld.cs](Runtime/Navigation/PhysicsNavigationWorld.cs) — `PhysicsNavigationWorld` | Конструктор принимает маску мира. `TryGround` ищет опору под центром и краями капсулы. `Clear` проверяет свободный объём. `CanTraverse` проверяет высоту шага, середину отрезка и проход капсулы. `TryJump` проверяет дугу прыжка по 12 отрезкам. |
| [Runtime/Navigation/JumpArc.cs](Runtime/Navigation/JumpArc.cs) — `JumpArc`, `NavigationWaypoint`, `IJumpNavigationWorld` | Конструктор дуги хранит начальные условия. `TryCreate` рассчитывает допустимую дугу из высоты, скорости, дальности и гравитации. `PositionAt` вычисляет позицию в момент времени. `NavigationWaypoint` хранит точку и признак прыжка. Интерфейс `TryJump` позволяет проверять прыжки при поиске пути. |
| [Runtime/Navigation/PathSearch.cs](Runtime/Navigation/PathSearch.cs) — `PathSearch`, `PathStatus`, внутренние `Node` и `Entry` | Конструктор и `Reset` задают начало, цель и параметры движения. `TryConnectStart` связывает фактическую позицию с сеткой. `Step` раскрывает один узел. `TryConnectGoal` проверяет подход к цели. `CanWalkDiagonal` предотвращает срезание углов. `AddEdge` учитывает стоимость перехода и штраф прыжка. |
| Вспомогательные методы `PathSearch` | `Key` определяет ключ клетки. `Acquire` повторно использует узлы. `Heuristic` оценивает остаток расстояния. `Push` и `Pop` управляют очередью приоритетов. `CopyPath` возвращает позиции, `CopyRoute` сохраняет также признаки прыжков. `TryCopyPartialRoute` при `Unreachable` или `BudgetExceeded` выбирает ближайший из обработанных узлов, который сокращает расстояние до игрока более чем на 0,1 м. `CopyRouteFrom` восстанавливает путь по связям узлов. |

Сетка поиска имеет шаг 1 м. Поиск ограничен 768 узлами и расстоянием 45 м от начала. Состояния результата — `Searching`, `Complete`, `Unreachable`, `BudgetExceeded`. Очередь общая для всей группы. За кадр служба обрабатывает до 40 шагов и сверяет затраченное время с ориентиром 2 мс после каждого шага. `TryCopyProgressRoute` позволяет начать движение по подтверждённой части пути до завершения поиска.

### Боевые классы

Все файлы этой таблицы расположены в [Runtime/Combat](Runtime/Combat/).

| Файл и типы | Методы и ответственность |
|---|---|
| [EnemyAttack.cs](Runtime/Combat/EnemyAttack.cs) — `IEnemyAttack` | `CanAttack` проверяет возможность атаки. `TryAttack` повторно проверяет условия в момент действия и возвращает результат. Для бомбы действие означает запуск запала. |
| [Damage.cs](Runtime/Combat/Damage.cs) — `Faction`, `DamageInfo`, `IDamageable`, `CombatLayers` | `DamageInfo` объединяет величину, сторону источника и точку удара. Контракт `IDamageable` задаёт `Faction` и `TakeDamage`. `CombatLayers.Enemy` хранит номер слоя врагов. |
| [EnemyHealth.cs](Runtime/Combat/EnemyHealth.cs) — `EnemyHealth` | `Initialize` задаёт HP. `TakeDamage` отсеивает недопустимые попадания. При ранении запускает `PlayHit`, при гибели отделяет модель через `DetachForDeath`, отключает игровой объект и уведомляет фабрику через `Died`. |
| [PlayerCombatTarget.cs](Runtime/Combat/PlayerCombatTarget.cs) — `PlayerCombatTarget` | `Awake` находит коллайдер и статистику. `AimPoint` и `Feet` задают центр и уровень ног. `GetBodyPointAtHeight` выбирает высоту удара в пределах тела. `TakeDamage` проверяет сторону атаки и передаёт попадание подписчику `HitReceived`. |
| [MeleeEnemyAttack.cs](Runtime/Combat/MeleeEnemyAttack.cs) — `MeleeEnemyAttack` | `CanAttack` и `TryAttack` используют `TryGetHitPoint` для проверки расстояния и преград с учётом перепада высоты. Попадание вызывает `TakeDamage` игрока. |
| [ArrowEnemyAttack.cs](Runtime/Combat/ArrowEnemyAttack.cs) — `ArrowEnemyAttack` | Конструктор принимает пул стрел. `TryAim` проверяет дистанцию, видимость и баллистику. `CanAttack` проверяет возможность выстрела. `TryAttack` уточняет прицел, добавляет разброс и запрашивает стрелу. |
| [ArrowBallistics.cs](Runtime/Combat/ArrowBallistics.cs) — `ArrowBallistics` | `TrySolve` вычисляет начальную скорость и время полёта с учётом гравитации. `ApplySpread` меняет направление в пределах заданного угла, сохраняя скорость. |
| [EnemyProjectilePool.cs](Runtime/Combat/EnemyProjectilePool.cs) — `EnemyProjectilePool` | `Fire` берёт свободную стрелу или создаёт экземпляр [Arrow.prefab](Prefabs/Arrow.prefab). `Return` выключает объект и возвращает его в запас. `RemoveOwnedBy` отзывает стрелы конкретного врага. `Clear` отзывает все активные стрелы. Ограничения — 64 в полёте и до 16 свободных на префаб. |
| [EnemyArrow.cs](Runtime/Combat/EnemyArrow.cs) — `EnemyArrow` | `Launch` задаёт позицию, скорость, цель и время жизни. `FixedUpdate` проверяет весь отрезок перемещения через `SphereCast` и возвращает стрелу в пул до передачи урона. `Deactivate` сбрасывает ссылки. |
| [EnemyWeaponMotion.cs](Runtime/Combat/EnemyWeaponMotion.cs) — `EnemyWeaponMotion` | `Play` начинает замах, `LateUpdate` и `ApplyPose` интерполируют положение. `ApplyReleasePose` задаёт позу в момент контакта или выстрела и проигрывает звук атаки. `Stop` возвращает исходное положение. |
| [BomberAttack.cs](Runtime/Combat/BomberAttack.cs) — `BomberAttack` | `CanAttack` проверяет близость и преграды. `TryAttack` останавливает движение и назначает время подрыва. `TryDetonate` завершает предупреждение, запускает вложенный фаербол и удаляет врага, если он ещё активен. `Cancel` сбрасывает таймер. |
| [BomberExplosion.cs](Runtime/Combat/BomberExplosion.cs) — `BomberExplosion` | `Detonate` передаёт владельца, цель, центр и радиус. `Explode` однократно проверяет укрытие и применяет урон. `Crater` передаёт радиус разрушения в менеджер чанков после проверки укрытия. |

### Как бомба использует фаербол

В [Bomber.prefab](Prefabs/Bomber.prefab) объект `Body/FireBall` связан с [исходным FireBall.prefab](../Game/Prefabs/Spells/FireBall.prefab). Он наследует данные, код подрыва, частицы и звук. Меш [Ember.asset](Models/Ember.asset), материал [Bomber.mat](Materials/Bomber.mat), положение огонька и параметры света заданы локально. Внешний вид снаряда игрока сохраняется.

1. Вложенный экземпляр имеет `manualDetonation = true`. У него удалены `Rigidbody`, `SphereCollider` и `ExplosionDestroyed`, выключен след полёта `FireLine`. Движение задаёт родительская бомба. Обычный фаербол жезла сохраняет собственную физику.
2. Когда заканчивается запал, `BomberAttack.TryDetonate` вызывает `BomberExplosion.Detonate`. Центр взрыва совпадает с центром капсулы врага. Радиус из `EnemyDefinition.bomberBlastRadius` передаётся в `FireBallData.Radius` в момент подрыва.
3. Общий `FireBallEffect.ExplodeAndDestroy` блокирует повторную обработку, вызывает виртуальный `Explosion.Explode`, затем `ExplosionParticles.CreateBoomParticle` и удаляет огонёк. `BomberExplosion` проверяет укрытие до разрушения. Чанки вырезают сферу радиусом 3 м по `bomberTerrainRadius`. Добычу от разрушений по-прежнему начисляют только заклинания игрока.
4. Если попадание смертельно, сигнал `PlayerStats.IsDied` может очистить всех врагов ещё до возврата из вызова урона. Поэтому `TryDetonate` проверяет, осталась ли бомба активной. При убийстве до окончания запала `EnemyAgent.OnDisable` отменяет подрыв.

При редактировании бомбы сохраняйте переопределения на вложенном экземпляре. Команда **Apply All** для него может перенести специфические настройки в общий префаб жезла.

### Визуальные эффекты, игрок и интерфейс

| Файл и класс | Методы и ответственность |
|---|---|
| [Runtime/Visuals/EnemyLocomotionVisual.cs](Runtime/Visuals/EnemyLocomotionVisual.cs) — `EnemyLocomotionVisual` | `LateUpdate` смешивает ожидание, шаги или парение, полёт, приземление и позу атаки. `AnimateLegsAndBody` двигает мечника и бомбу. `AnimateHover` задаёт позы лучника. `OnDisable` восстанавливает исходную позу. |
| [Runtime/Visuals/EnemyAudioCue.cs](Runtime/Visuals/EnemyAudioCue.cs) — `EnemyAudioCue` | `Update` проигрывает звуки присутствия. `PlayAttack` озвучивает удар или выстрел. `PlayHit` озвучивает ранение. `DeathClip` передаётся отделённой модели. |
| [Runtime/Visuals/EnemyDeathVisual.cs](Runtime/Visuals/EnemyDeathVisual.cs) — `EnemyDeathVisual` | `Begin` определяет направление падения и опору, включает пространственный звук. `Update` наклоняет и уменьшает модель, затем удаляет её. `SyncAudio` учитывает паузу. |
| [Runtime/Visuals/BomberVisual.cs](Runtime/Visuals/BomberVisual.cs) — `BomberVisual` | `Awake` запоминает исходные размеры, свет и звук. `Arm` включает предупреждение. `LateUpdate` увеличивает корпус и огонёк, ускоряет пульсацию. `SyncWarningAudio` подстраивает высоту и длительность звука, учитывает паузу. `Detonate` завершает предупреждение, `CancelWarning` и `OnDisable` восстанавливают параметры. Урон рассчитывается отдельно. |
| [Runtime/Player/PlayerCombat.cs](Runtime/Player/PlayerCombat.cs) — `PlayerCombat` | `ApplyHit` обрабатывает попадание. `BeginDeath` вызывает `PlayerWandInput.LockForDeath` и фиксирует тело. `LateUpdate` анимирует камеру и затемнение, затем вызывает `ExpeditionFinale.ShowDefeat`. |
| [Runtime/Player/PlayerHealthHud.cs](Runtime/Player/PlayerHealthHud.cs) — `PlayerHealthHud` | `SetHealth` обновляет число и шкалу. `SetScreenFeedback` управляет красной виньеткой и затемнением при гибели. `UpdateFeedback` подсвечивает попадание и низкое здоровье. |

[ExpeditionFinale.cs](../Scripts/Spell/ExpeditionFinale.cs) останавливает отсчёт времени при гибели игрока. `PrepareResults` приостанавливает мир, отключает управление и меню паузы, освобождает курсор. [FinaleView.cs](../Scripts/UI/FinaleView.cs) в `Defeat` выводит время экспедиции, `TotalBlocksMined`, `DestructionLevel` и `SumCoins`. Кнопка «Начать новый забег» вызывает `SceneLoader.LoadGame`.

Новый забег создаёт шахту и игрока заново. Инвентарь, баланс, навыки и счётчик добычи начинаются с нуля. По умолчанию меняется сид мира. При включённом `useFixedWorldSeed` исходный рельеф повторяется.

### Связи с существующим проектом

Общие компоненты ниже лежат за пределами `Assets/Enemies`. Перечислены методы, задействованные в бою.

| Файл | Точки связи |
|---|---|
| [Scripts/Spell/FireBallEffect.cs](../Scripts/Spell/FireBallEffect.cs) | `ImpactMask` задаёт слои столкновений. `OnCollisionEnter` вычисляет точку взрыва у поверхности. `ExplodeAndDestroy` передаёт её в `Explosion.Explode` и блокирует повторные подрывы. |
| [Scripts/Spell/FireBallData.cs](../Scripts/Spell/FireBallData.cs), [Explosion.cs](../Scripts/Spell/Explosion.cs), [ExplosionParticles.cs](../Scripts/Spell/ExplosionParticles.cs) | `FireBallData` хранит параметры, включая радиус. `Explosion.Awake` получает данные и менеджер мира при его наличии. `Explode` переопределяют конкретные реализации. `OnDrawGizmosSelected` показывает радиус. `ExplosionParticles.Awake` подготавливает величины для расчёта частиц. `CreateBoomParticle` создаёт огонь, дым и звук. |
| [Scripts/Spell/ExplosionDestroyed.cs](../Scripts/Spell/ExplosionDestroyed.cs) | `SetCaster` запоминает владельца. `DamageCaster` измеряет расстояние через `PlayerCombatTarget.ClosestBodyPoint`, проверяет укрытие и вызывает `TakeSelfDamage`. `Explode` учитывает каждого врага один раз. |
| [Scripts/Voxel/World/ChunkManager.cs](../Scripts/Voxel/World/ChunkManager.cs) | `DestroyBlocksInChunks` связывает добычу с владельцем выстрела. `CanPublishMining` проверяет получателя перед начислением. `DestroyBlocksFromEnemyBlast` вызывает общий код удаления блоков и пересборки коллайдеров без наград. |
| [Scripts/Wand/WandEffectDestroyed.cs](../Scripts/Wand/WandEffectDestroyed.cs) | `TryEffectLeft` привязывает снаряд к игроку и расходует ману. Если при выстреле в упор точка запуска оказалась у поверхности или за ней, фаербол взрывается в точке под прицелом. В остальных случаях `TryGetMuzzleImpact` проверяет путь от наконечника жезла до точки запуска. |
| [Scripts/Player/Player/PlayerStats.cs](../Scripts/Player/Player/PlayerStats.cs) | `Hp` при гибели вызывает `IsDied`. `CanReceiveMiningRewards` разрешает начисление добычи только живому игроку текущего забега. |
| [Scripts/Player/PlayerController.cs](../Scripts/Player/PlayerController.cs) | `SetCombatCameraOffset` применяет смещение камеры при взрывах, попаданиях и гибели. |
| [Scripts/Player/PlayerWandInput.cs](../Scripts/Player/PlayerWandInput.cs) и [Scripts/UI/PauseMenuController.cs](../Scripts/UI/PauseMenuController.cs) | `PlayerWandInput.OnClickKeyE` и `CloseWorkshop` останавливают и восстанавливают время. `ConsumeWorkshopEscape` предотвращает одновременное закрытие мастерской и открытие паузы. `PauseMenuController.Update`, `Pause`, `Resume` и `OnDestroy` согласуют оба меню и возвращают прежнюю скорость игры. |

## Проверки и диагностика

### Сценарии автоматической проверки

Для проверки поиска подойдите к спуску и вызовите в Play Mode `EnemyPlayChecks.CheckLowerFloor(playerFeet)` с координатами ног на верхнем этаже. Метод вернёт свободную точку на следующем этаже в пределах радиуса или сообщит, что площадка не найдена. На площадке интервал между спавнами сокращён для проверки лимита. В шахте проверяются настройки игровой сцены и выстрел из жезла игрока.

| Сценарий | Наблюдаемый результат |
|---|---|
| Лимит и частота | Настройки сцены и компонента, в тесте с уменьшенным лимитом 50 одновременно активных врагов, блокировка 51-го, заполнение освободившегося места. |
| Два варианта фаербола | Unity подтвердила ссылку на один и тот же префаб. У переносимого фаербола принудительно обнулили время жизни. Он дождался запала. Летящий снаряд игрока уничтожил другую бомбу до взрыва. |
| Навигация и бой | Пройдены 36 вариантов поворота, проверки препятствий, прыжка, укрытия, удара сверху, стрельбы, отмены подрыва и смертельного попадания. |
| Дополнительный запуск в SampleScene | Генерация чанков, появление всех трёх типов и движение врага к игроку. Затем при 1 HP игрок стреляет под ноги и возвращается на старт с доступным управлением. |
| Реакция на урон | `CheckDamageReactions` проверяет отклонение и падение модели, освобождение места в группе, движение камеры, красную виньетку, уменьшение урона с расстоянием и укрытие. |
| Новый забег | `RunMine` проверяет смертельный выстрел под ноги, статистику и паузу на экране поражения, нажатие кнопки и замену мира, обнуление ресурсов и навыков, восстановление здоровья, маны и управления. |
| Непрерывная погоня | Подход к закрытому проходу, возобновление погони после открытия, подход под левитирующего игрока и удар после его приземления. |
| Камера и исчезновение | Запрет появления в видимом тоннеле, появление после поворота камеры, полный новый отсчёт после повторного ухода из кадра и задержка при большом расстоянии. |
| Разрушение и внешний вид | Вырезаются блоки на границе чанков, обновляется коллайдер, добыча не начисляется. Сверяются масштаб, капсулы и звуковые ссылки префабов. |

### Как повторить автоматические проверки

Закройте проект в Unity и откройте PowerShell в корне SpellMineVoxel. Чтобы оставить редактор открытым, запускайте проверки на отдельной копии проекта. Встроенный тест выходит из редактора сам. Флаг `-quit` прервёт асинхронную часть.

```powershell
$editor = 'C:\Program Files\Unity\Hub\Editor\6000.5.6f1\Editor\Unity.exe'
$project = (Get-Location).Path
$log = Join-Path $project 'Logs\EnemyChecks.log'
$arguments = @('-batchmode', '-projectPath', ('"' + $project + '"'),
               '-executeMethod', 'EnemyPlayChecks.Run', '-logFile', ('"' + $log + '"'))
$run = Start-Process -FilePath $editor -ArgumentList $arguments -WindowStyle Hidden -Wait -PassThru
$run.ExitCode
Select-String -LiteralPath $log -Pattern '^PASS ', 'Exception:', 'Assertion failed', 'error CS'
```

Успешное завершение даёт код 0 и строку `PASS enemy integration`. Тест проверяет настройки SampleScene, а бой разыгрывает на отдельной площадке. Для прогона в сгенерированной шахте замените значение `-executeMethod` на `EnemyPlayChecks.RunMine`.

| Файл | Что проверяет |
|---|---|
| [Editor/EnemyPlayChecks.cs](Editor/EnemyPlayChecks.cs) — `EnemyPlayChecks` | `Run` проверяет ссылки и лимит в SampleScene, открывает пустую сцену и планирует вход в Play Mode. Статический конструктор подключает обработчик запуска. `Tick` продолжает проверку раз в кадр, следит за тайм-аутом и завершает редактор. `Prefab` загружает префаб по имени. `Require` прерывает тест при нарушении условия. |
| `EnemyPlayChecks`, игровые сценарии | `CheckCapacity` проверяет лимит и пополнение группы. `CheckPursuit` и `CheckAirbornePursuit` проверяют погоню в тоннеле и под левитирующим игроком. `CheckDespawn` проверяет задержку и сброс. `CheckBomberTerrain` подрывает бомбу рядом с двумя чанками. `CheckPresentation` проверяет модели и звуковые ссылки. `RunMine` открывает игровую сцену и проверяет спавн с ускоренным интервалом и включённым появлением на поверхности. |
| [Editor/EnemyNavigationChecks.cs](Editor/EnemyNavigationChecks.cs) — `EnemyNavigationChecks` | `Run` исполняется в Play Mode. `CheckTurn` проверяет 36 сочетаний ширины, направления, поворота и смещения старта. `CheckLowCeiling`, `CheckJump`, `CheckSpawn` проверяют низкий потолок, прыжок и ограничения появления. `WithFixture` и `Box` создают временную геометрию, `Solve` выполняет поиск, `Require` проверяет результат. |

### Что смотреть в игре

- **Враги не появляются.** Проверьте `player`, камеру, массив `spawnOrder`, слой Enemy, наличие коллайдеров мира и свободной площадки вне обзора. В полностью закрытой комнате система повторит поиск позже.
- **Враг остановился.** Выделите экземпляр в Scene View с включёнными Gizmos. Если путь перекрыт, враг может ждать у ближайшей доступной точки. Проверьте доступность прохода для капсулы шириной 0,7 м и высотой 1,8 м. Перепад или провал может требовать прыжка.
- **Бомба не взрывается.** Проверьте, что вложенный FireBall активен, на нём остались `BomberExplosion`, `FireBallEffect`, `ExplosionParticles` и `FireBallData`, а игра снята с паузы.
- **Проверка экономики.** Дождитесь подрыва рядом с породой. Бомба должна вырезать блоки, а запас материалов остаться прежним. Выстрелите жезлом по жиле и проверьте начисление.

Проверка лимита подтверждает число одновременно активных врагов. Для оценки производительности на целевом компьютере нужен отдельный замер в Unity Profiler в реальной шахте с полной группой.
