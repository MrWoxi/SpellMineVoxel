# Враги SpellMineVoxel

Памятка для разработки и настройки в Unity 6000.5.6f1. Этот файл лежит в `Assets/Enemies`. Ссылки на исходники открываются относительно него. Вся логика врагов использует пространство имён `SpellMineVoxel.Enemies`, навигация находится в `SpellMineVoxel.Enemies.Navigation`.

[Настройки](#с-чего-начать) · [Сравнение с источниками](#что-изменилось-и-почему) · [Появление](#появление-и-поведение) · [Поведение](#управление-одним-врагом) · [Навигация](#навигация-в-разрушаемой-шахте) · [Бой](#боевые-классы) · [Фаербол](#как-бомба-использует-фаербол) · [Интеграция](#связи-с-существующим-проектом) · [Проверки](#проверки-и-диагностика)

## С чего начать

Откройте [SampleScene](../Game/Scenes/SampleScene.unity), выберите корневой объект `EnemyEncounter` и нажмите Play. После генерации мира дождитесь первой свободной площадки. Мечник побежит за игроком, затем придёт бомба, потом лучник. Порядок повторяется. Рядом с верстаком клавиша **E** останавливает бой на время покупок. **Esc** закрывает мастерскую. Следующее нажатие **Esc** открывает паузу.

| Что менять | Где | Текущие значения |
|---|---|---|
| Частота и число врагов | `SampleScene → EnemyEncounter` | `firstSpawnDelay` 7 с, `spawnInterval` 9 с, `maximumEnemies` 20 |
| Расстояния от ног игрока | Там же | `minimumRadius` 9 м, `maximumRadius` 16 м, `despawnRadius` 36 м |
| Очерёдность | Там же, массив `spawnOrder` | [Swordsman](Prefabs/Swordsman.prefab) → [Bomber](Prefabs/Bomber.prefab) → [Archer](Prefabs/Archer.prefab) |
| Поиск земли и укрытия | Там же, `worldMask` | Слой Default. Отдельный слой Enemy с номером 12 задан в [TagManager.asset](../../ProjectSettings/TagManager.asset) |
| Скорость, запас HP, атака и прыжки | [Definitions](Definitions/) | Правьте соответствующий файл типа врага в Inspector |
| Внешний вид и звук | [Models](Models/), [Materials](Materials/), [Audio](Audio/), [Prefabs](Prefabs/) | Меши комплекта Crypt, палитра, снаряжение, звук запала и ссылки компонентов |
| Код и проверки | [Runtime](Runtime/), [Editor](Editor/) | Игровой код отделён от проверок, которые запускаются только в редакторе |

Изменять значения существующего объекта нужно в Inspector сцены. Начальные значения в файле C# применяются к новым компонентам. Для смены лимита по умолчанию в будущих сценах обновите и поле `maximumEnemies` в [EnemyEncounter.cs](Runtime/EnemyEncounter.cs). При смене базового баланса проверьте ожидания тестов.

| Параметр | [Мечник](Definitions/Swordsman.asset) | [Бомба](Definitions/Bomber.asset) | [Лучник](Definitions/Archer.asset) |
|---|---:|---:|---:|
| `health`, HP | 3 | 1 | 2 |
| `moveSpeed`, м/с | 3,5 | 5,8 | 3 |
| `attackRange`, м | 1,8 | 2,2 до начала запала | 14 |
| `damage`, HP | 9 | 26 | 6 |
| `attackInterval`, с | 1,35 | одноразовая атака | 2,4 |
| Особенности | замах перед ударом | `bomberFuseSeconds` 0,9 с, `bomberBlastRadius` 3,5 м | `projectileSpeed` 18 м/с, `arrowSpreadDegrees` 3° |

Один взрыв фаербола игрока снимает 1 HP с каждого задетого врага. Для спасения от бомбы достаточно одного попадания до окончания запала. Другие варианты — уйти за радиус подрыва или за сплошную преграду. Если бомба уже начала отсчёт, она останется на месте и взорвётся даже после ухода игрока.

## Модели Crypt

Готовые персонажи находятся в [Prefabs](Prefabs/). В [Models/Source~](Models/Source~/) сохранены исходные GLB из архива `SpellMineVoxel-Crypt.zip` для редактирования в Blender. Папку с суффиксом `~` открывайте через проводник. В игре используются подготовленные меши Unity `.asset` из [Models](Models/). Изменения в GLB нужно переносить в меши отдельно.

| Исходная модель | Состав префаба |
|---|---|
| [Swordsman.glb](Models/Source~/Swordsman.glb) | Мёртвый воин. `SwordsmanBody` и `SwordsmanBoot` образуют тело и ноги. На узле `WeaponPivot/Sword_01` установлен меш `Sword_Rust`. |
| [Archer.glb](Models/Source~/Archer.glb) | Призрачный лучник. Колчан входит в `ArcherBody`. Обе части савана используют меш `ArcherBoot`. Корпус, саван и лук `Bow_Yew` движутся вместе под `HoverRoot`. Точка выпуска стрелы находится в `HoverRoot/WeaponPivot/Bow_01/ArrowLaunchPoint`. |
| [Arrow_Yew.glb](Models/Source~/Arrow_Yew.glb) | В [Arrow.prefab](Prefabs/Arrow.prefab) визуальная модель повёрнута из локальной оси +Y вдоль направления полёта +Z. Наконечник совпадает с точкой проверки столкновений. |
| [Bomber.glb](Models/Source~/Bomber.glb) | Корпус с черепом `BomberBody`, ноги `BomberBoot` и огонёк `Ember`. Огонёк отображает вложенный фаербол. |

[Stone.asset](Materials/Stone.asset) хранит 64 цвета палитры Resurrect 64, [Glow.asset](Materials/Glow.asset) задаёт свечение отдельных деталей. Обе текстуры используют точечную фильтрацию без mip-уровней. Саван непрозрачный. Коллайдеры движения и параметры боя сохранены. Старые FBX остаются в папке моделей, игровые префабы используют комплект Crypt.

## Что изменилось и почему

Скрипты, ресурсы и проверки собраны в `Assets/Enemies`. Папка `Assets/Game/Enemies` стала корнем модуля, `Assets/Scripts/Enemies` переехала в `Runtime`, а `Assets/Editor/Enemies` — в `Editor`. Сохранены файлы `.meta` и связи по GUID. Сцену, игрока, общий фаербол и настройки слоёв используют и другие системы, поэтому они остались по исходным путям. Граница модуля проходит по папке и пространству имён. Для переноса в другую игру потребуются перечисленные ниже зависимости.

| С чем сверяли | Что применено в проекте | Решение и границы |
|---|---|---|
| [Unity, состояния и сигналы атаки](https://unity.com/blog/how-enemy-ai-works-video-games) | `EnemyAgent` выбирает погоню или атаку. Игрок видит замах или запал. | Пока враг активен, он знает позицию игрока независимо от расстояния, препятствий и направления взгляда. Бомба проверяет запал каждый физический шаг, чтобы не ждать следующего решения ИИ. |
| [Unity, разделение настроек и логики](https://unity.com/how-to/separate-game-data-logic-scriptable-objects) | `EnemyDefinition` хранит общие параметры типа. Текущее HP, путь и время подрыва принадлежат конкретному врагу. | Изменение здоровья одного экземпляра не затрагивает остальные. |
| [Unity Learn, фабрика](https://learn.unity.com/tutorial/65e0df08edbc2a2447bf0b98?version=6.0) и [Unity, шаблон Strategy](https://unity.com/blog/game-programming-patterns-update-ebook) | `EnemyFactory` связывает префаб с реализацией `IEnemyAttack`. | Атаки разделены. У бомбы индивидуальный таймер. Для нового вида атаки всё ещё потребуется изменить `EnemyKind` и `EnemyFactory.Bind`. |
| [Red Blob Games, поиск пути A*](https://www.redblobgames.com/pathfinding/a-star/introduction.html) | `PathSearch` ищет последовательность переходов. `PhysicsNavigationWorld` проверяет геометрию, `EnemyAgent` движется по точкам. | После разрушения блоков возможна потеря опоры. Переходы проверяются повторно. Видимость в точке появления сама по себе не гарантирует проходимость маршрута. |
| [Unity, повторное использование объектов](https://docs.unity.com/en-us/engine/6000.0/manual/analysis/performance-memory/managed-memory/optimizing-code-managed-memory/reusable-code) | `EnemyProjectilePool` возвращает стрелы после попадания или истечения времени полёта. Поиск повторно использует узлы. | При интервале 9 с сами враги создаются через `Instantiate`. Переход на пул врагов стоит оценивать по профилированию с учётом сброса здоровья, таймеров, пути и подписок. |
| [Unity, вложенные префабы](https://docs.unity3d.com/6000.5/Documentation/Manual/NestedPrefabs.html) и [локальные изменения компонентов](https://docs.unity3d.com/6000.5/Documentation/Manual/PrefabInstanceOverrides.html) | Огонёк бомбы связан с исходным `FireBall.prefab`. | Эффекты и метод подрыва общие. Меш, материал и особые параметры бомбы переопределены локально. |

## Карта игрового кода

Путь каждого файла ниже начинается от `Assets/Enemies`. В скобках после имени класса перечислены связанные типы из того же файла. Конструкторы задают зависимости экземпляра.

### Появление и поведение

| Файл и типы | Методы и ответственность |
|---|---|
| [Runtime/EnemyDefinition.cs](Runtime/EnemyDefinition.cs) — `EnemyDefinition`, `EnemyKind` | `ScriptableObject` без методов хранит параметры типа. `EnemyKind` выбирает Swordsman, Archer или Bomber. Порядок значений важен для сериализованных настроек. |
| [Runtime/EnemyEncounter.cs](Runtime/EnemyEncounter.cs) — `EnemyEncounter` | `OnValidate` упорядочивает радиусы. `Awake` проверяет ссылки и слой, подключает игрока, навигацию, планировщик, фабрику и пул стрел. `OnEnable` назначает первый срок и подписывается на смерть. `Start` регистрирует вручную размещённых дочерних врагов. `Update` проверяет лимит и время, удаляет далёких врагов и запрашивает точку появления. `ResetEncounter` очищает бой и возвращает очередь к мечнику. `OnDisable` снимает подписку и очищает фабрику. |
| [Runtime/Spawning/EnemySpawnPlanner.cs](Runtime/Spawning/EnemySpawnPlanner.cs) — `EnemySpawnPlanner` | Конструктор принимает источник геометрии и маску. `TryFind` перебирает 16 угловых проб, затем направления вдоль осей узкого тоннеля. `VoxelCenter` ставит пробу в центр клетки по X и Z. `TryColumn` проверяет высоту, опору, расстояние, прямую видимость и свободную капсулу. |
| [Runtime/EnemyFactory.cs](Runtime/EnemyFactory.cs) — `EnemyFactory` | Конструктор получает цель и общие сервисы. `Spawn` создаёт префаб лицом к игроку. `Bind` выбирает атаку, вызывает `Initialize` и добавляет врага в список. `Unregister` освобождает место после смерти. `RemoveFar` удаляет далёких врагов и их стрелы. `DespawnAt` снимает подписку и удаляет экземпляр. `Clear` завершает все атаки и очищает пул активных стрел. |

Время отсчитывается по игровым часам. Если площадка не найдена, следующая попытка произойдёт через секунду с тем же типом врага. После успешного появления индекс сдвигается. При заполненной группе очередной враг может прийти сразу после освобождения места, если срок уже наступил. Лимит относится к автоматическому спавну. Установленные вручную дочерние враги занимают места, прямой вызов `EnemyFactory.Spawn` обходит планировщик.

### Управление одним врагом

В [Runtime/EnemyAgent.cs](Runtime/EnemyAgent.cs) находятся `EnemyAgent` и перечисление `EnemyState`. Возможные состояния — `Chase` (погоня) и `Attack` (атака). Враг сразу преследует живого игрока. При каждом новом поиске пути он получает текущую позицию ног игрока из `PlayerCombatTarget.Feet`. Поворот за угол, уход за спину или длительное укрытие не прекращают погоню.

Стены по-прежнему блокируют атаки. Если путь полностью перекрыт, враг старается приблизиться к игроку по доступным клеткам и повторяет поиск. Когда в стене открывается проход, он может продолжить преследование. Правила выбора места появления и удаления дальше 36 м сохранены.

| Методы | Что происходит |
|---|---|
| `Initialize` | Связывает цель, стратегию атаки, здоровье, контроллер движения и службу пути. Запускает погоню. |
| `FixedUpdate`, `Think` | Физический шаг обрабатывает активный запал, прыжок, момент атаки и движение. Примерно раз в 0,2 с `Think` проверяет доступность атаки, выбирает состояние и при необходимости запрашивает путь. |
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
| [Runtime/Navigation/EnemyPathService.cs](Runtime/Navigation/EnemyPathService.cs) — `EnemyPathService` | `Initialize` создаёт адаптер физики. `Request` ставит врага в очередь без дублей. `Cancel` убирает запрос. `Update` по очереди даёт врагам один шаг поиска и переносит незавершённые запросы в конец. |
| [Runtime/Navigation/INavigationWorld.cs](Runtime/Navigation/INavigationWorld.cs) — `INavigationWorld` | Интерфейс `TryGround` и `CanTraverse` определяет, где можно стоять и как переходить между опорами. Позиции обозначают ноги персонажа. |
| [Runtime/Navigation/PhysicsNavigationWorld.cs](Runtime/Navigation/PhysicsNavigationWorld.cs) — `PhysicsNavigationWorld` | Конструктор принимает маску мира. `TryGround` ищет опору под центром и краями капсулы. `Clear` проверяет свободный объём. `CanTraverse` проверяет высоту шага, середину отрезка и проход капсулы. `TryJump` проверяет дугу прыжка по 12 отрезкам. |
| [Runtime/Navigation/JumpArc.cs](Runtime/Navigation/JumpArc.cs) — `JumpArc`, `NavigationWaypoint`, `IJumpNavigationWorld` | Конструктор дуги хранит начальные условия. `TryCreate` рассчитывает допустимую дугу из высоты, скорости, дальности и гравитации. `PositionAt` вычисляет позицию в момент времени. `NavigationWaypoint` хранит точку и признак прыжка. Интерфейс `TryJump` позволяет проверять прыжки при поиске пути. |
| [Runtime/Navigation/PathSearch.cs](Runtime/Navigation/PathSearch.cs) — `PathSearch`, `PathStatus`, внутренние `Node` и `Entry` | Конструктор и `Reset` задают начало, цель и параметры движения. `TryConnectStart` связывает фактическую позицию с сеткой. `Step` раскрывает один узел. `TryConnectGoal` проверяет подход к цели. `CanWalkDiagonal` предотвращает срезание углов. `AddEdge` учитывает стоимость перехода и штраф прыжка. |
| Вспомогательные методы `PathSearch` | `Key` определяет ключ клетки. `Acquire` повторно использует узлы. `Heuristic` оценивает остаток расстояния. `Push` и `Pop` управляют очередью приоритетов. `CopyPath` возвращает позиции, `CopyRoute` сохраняет также признаки прыжков. `TryCopyPartialRoute` при `Unreachable` или `BudgetExceeded` выбирает ближайший из обработанных узлов, который сокращает расстояние до игрока более чем на 0,1 м. `CopyRouteFrom` восстанавливает путь по связям узлов. |

Сетка поиска имеет шаг 1 м. Поиск ограничен 768 узлами и расстоянием 45 м от начала. Состояния результата — `Searching`, `Complete`, `Unreachable`, `BudgetExceeded`. Очередь общая для всей группы. За кадр служба обрабатывает до 24 шагов и сверяет затраченное время с ориентиром 1,5 мс после каждого шага. Фактическое время кадра зависит и от остальных игровых систем.

### Боевые классы

Все файлы этой таблицы расположены в [Runtime/Combat](Runtime/Combat/).

| Файл и типы | Методы и ответственность |
|---|---|
| [EnemyAttack.cs](Runtime/Combat/EnemyAttack.cs) — `IEnemyAttack` | `CanAttack` проверяет возможность атаки. `TryAttack` повторно проверяет условия в момент действия и возвращает результат. Для бомбы действие означает запуск запала. |
| [Damage.cs](Runtime/Combat/Damage.cs) — `Faction`, `DamageInfo`, `IDamageable`, `CombatLayers` | `DamageInfo` объединяет величину, сторону источника и точку удара. Контракт `IDamageable` задаёт `Faction` и `TakeDamage`. `CombatLayers.Enemy` хранит номер слоя врагов. |
| [EnemyHealth.cs](Runtime/Combat/EnemyHealth.cs) — `EnemyHealth` | `Initialize` задаёт HP конкретного врага. `TakeDamage` отсеивает дружественный и неположительный урон, при нуле вызывает `Died`, выключает объект и удаляет его. Гибель бомбы отменяет незавершённый запал. |
| [PlayerCombatTarget.cs](Runtime/Combat/PlayerCombatTarget.cs) — `PlayerCombatTarget` | `Awake` находит коллайдер и статистику. `AimPoint` и `Feet` задают центр и уровень ног. `GetBodyPointAtHeight` выбирает высоту удара в пределах тела. `TakeDamage` проверяет сторону атаки и передаёт попадание подписчику `HitReceived`. |
| [MeleeEnemyAttack.cs](Runtime/Combat/MeleeEnemyAttack.cs) — `MeleeEnemyAttack` | `CanAttack` и `TryAttack` используют `TryGetHitPoint` для проверки расстояния и преград с учётом перепада высоты. Попадание вызывает `TakeDamage` игрока. |
| [ArrowEnemyAttack.cs](Runtime/Combat/ArrowEnemyAttack.cs) — `ArrowEnemyAttack` | Конструктор принимает пул стрел. `TryAim` проверяет дистанцию, видимость и баллистику. `CanAttack` проверяет возможность выстрела. `TryAttack` уточняет прицел, добавляет разброс и запрашивает стрелу. |
| [ArrowBallistics.cs](Runtime/Combat/ArrowBallistics.cs) — `ArrowBallistics` | `TrySolve` вычисляет начальную скорость и время полёта с учётом гравитации. `ApplySpread` меняет направление в пределах заданного угла, сохраняя скорость. |
| [EnemyProjectilePool.cs](Runtime/Combat/EnemyProjectilePool.cs) — `EnemyProjectilePool` | `Fire` берёт свободную стрелу или создаёт экземпляр [Arrow.prefab](Prefabs/Arrow.prefab). `Return` выключает объект и возвращает его в запас. `RemoveOwnedBy` отзывает стрелы конкретного врага. `Clear` отзывает все активные стрелы. Ограничения — 64 в полёте и до 16 свободных на префаб. |
| [EnemyArrow.cs](Runtime/Combat/EnemyArrow.cs) — `EnemyArrow` | `Launch` задаёт позицию, скорость, цель и время жизни. `FixedUpdate` проверяет весь отрезок перемещения через `SphereCast` и возвращает стрелу в пул до передачи урона. `Deactivate` сбрасывает ссылки. |
| [EnemyWeaponMotion.cs](Runtime/Combat/EnemyWeaponMotion.cs) — `EnemyWeaponMotion` | `Awake` сохраняет исходную позу. `Play` начинает замах, `LateUpdate` и `ApplyPose` интерполируют положение. `ApplyReleasePose` задаёт позу в момент контакта или выстрела. `Stop` и `OnDisable` возвращают исходное положение. |
| [BomberAttack.cs](Runtime/Combat/BomberAttack.cs) — `BomberAttack` | `CanAttack` проверяет близость и преграды. `TryAttack` останавливает движение и назначает время подрыва. `TryDetonate` завершает предупреждение, запускает вложенный фаербол и удаляет врага, если он ещё активен. `Cancel` сбрасывает таймер. |
| [BomberExplosion.cs](Runtime/Combat/BomberExplosion.cs) — `BomberExplosion` | Реализация `Explosion` для врага. `Awake` получает данные и эффект фаербола без обращения к чанкам. `Detonate` передаёт владельца, цель, центр и радиус. `Explode` однократно применяет урон. `CanReachTarget` проверяет расстояние и прямую видимость в начале и конце запала. |

### Как бомба использует фаербол

В [Bomber.prefab](Prefabs/Bomber.prefab) объект `Body/FireBall` связан с [исходным FireBall.prefab](../Game/Prefabs/Spells/FireBall.prefab). Он наследует данные, код подрыва, частицы и звук. Меш [Ember.asset](Models/Ember.asset), материал [Bomber.mat](Materials/Bomber.mat), положение огонька и параметры света заданы локально. Внешний вид снаряда игрока сохраняется.

1. Вложенный экземпляр имеет `manualDetonation = true`. У него удалены `Rigidbody`, `SphereCollider` и `ExplosionDestroyed`, выключен след полёта `FireLine`. Движение задаёт родительская бомба. Обычный фаербол жезла сохраняет собственную физику.
2. Когда заканчивается запал, `BomberAttack.TryDetonate` вызывает `BomberExplosion.Detonate`. Центр взрыва совпадает с центром капсулы врага. Радиус из `EnemyDefinition.bomberBlastRadius` передаётся в `FireBallData.Radius` в момент подрыва.
3. Общий `FireBallEffect.ExplodeAndDestroy` блокирует повторную обработку, вызывает виртуальный `Explosion.Explode`, затем `ExplosionParticles.CreateBoomParticle` и удаляет огонёк. Фаербол жезла использует `ExplosionDestroyed`, а бомба — `BomberExplosion`. Вражеский взрыв не вызывает `DestroyBlocksInChunks` и не начисляет материалы.
4. Если попадание смертельно, сигнал `PlayerStats.IsDied` может очистить всех врагов ещё до возврата из вызова урона. Поэтому `TryDetonate` проверяет, осталась ли бомба активной. При убийстве до окончания запала `EnemyAgent.OnDisable` отменяет подрыв.

При редактировании бомбы сохраняйте переопределения на вложенном экземпляре. Команда **Apply All** для него может перенести специфические настройки в общий префаб жезла.

### Визуальные эффекты, игрок и интерфейс

| Файл и класс | Методы и ответственность |
|---|---|
| [Runtime/Visuals/EnemyLocomotionVisual.cs](Runtime/Visuals/EnemyLocomotionVisual.cs) — `EnemyLocomotionVisual` | `Awake` запоминает позу, `OnEnable` — позицию и фазу. `LateUpdate` вычисляет шаги мечника и бомбы по пройденному расстоянию. При назначенном `hoverRoot` лучник плавно парит с периодом 2,4 с и останавливается на паузе. `OnDisable` восстанавливает исходную позу. |
| [Runtime/Visuals/BomberVisual.cs](Runtime/Visuals/BomberVisual.cs) — `BomberVisual` | `Awake` запоминает исходные размеры, свет и звук. `Arm` включает предупреждение. `LateUpdate` увеличивает корпус и огонёк, ускоряет пульсацию. `SyncWarningAudio` подстраивает высоту и длительность звука, учитывает паузу. `Detonate` завершает предупреждение, `CancelWarning` и `OnDisable` восстанавливают параметры. Урон рассчитывается отдельно. |
| [Runtime/Player/PlayerCombat.cs](Runtime/Player/PlayerCombat.cs) — `PlayerCombat` | `Awake` запоминает старт и компоненты. `Initialize` связывает статистику и цель. `Bind` и `Unbind` управляют подписками из `OnEnable` и `OnDisable`. `ApplyHit` вычитает HP с учётом защиты. `QueueRespawn` откладывает возрождение до `LateUpdate`. `Respawn` восстанавливает позицию и HP, включает защиту на 3 с. `OnDestroy` удаляет панель. |
| [Runtime/Player/PlayerHealthHud.cs](Runtime/Player/PlayerHealthHud.cs) — `PlayerHealthHud` | Конструктор и `Rect`, `Image`, `Text` создают панель в левом нижнем углу. `Show`, `Hide`, `Destroy` управляют её видимостью и временем жизни. `SetHealth` обновляет число и шкалу. `UpdateFeedback` подсвечивает попадание, низкое здоровье и защиту после возрождения. |

В текущей игровой сессии после гибели сохраняются ресурсы, монеты, улучшения и состояние шахты. Возвращение к старту не перезагружает сцену. Открытая мастерская и пауза останавливают игровые часы и запал.

### Связи с существующим проектом

Общие компоненты ниже лежат за пределами `Assets/Enemies`. Перечислены методы, задействованные в бою.

| Файл | Точки связи |
|---|---|
| [Scripts/Spell/FireBallEffect.cs](../Scripts/Spell/FireBallEffect.cs) | `FireBallEffect.Awake` подготавливает компоненты и маску столкновений. `OnCollisionEnter` и `FixedUpdate` пропускают автоматический подрыв при `manualDetonation`. `ExplodeAndDestroy` — единый вход для обоих вариантов фаербола. |
| [Scripts/Spell/FireBallData.cs](../Scripts/Spell/FireBallData.cs), [Explosion.cs](../Scripts/Spell/Explosion.cs), [ExplosionParticles.cs](../Scripts/Spell/ExplosionParticles.cs) | `FireBallData` хранит параметры, включая радиус. `Explosion.Awake` получает данные и менеджер мира при его наличии. `Explode` переопределяют конкретные реализации. `OnDrawGizmosSelected` показывает радиус. `ExplosionParticles.Awake` подготавливает величины для расчёта частиц. `CreateBoomParticle` создаёт огонь, дым и звук. |
| [Scripts/Spell/ExplosionDestroyed.cs](../Scripts/Spell/ExplosionDestroyed.cs) | `ExplosionDestroyed.Explode` разрушает породу от имени игрока, сохраняет физический импульс и устраняет повторный урон по нескольким коллайдерам одного `EnemyHealth`. |
| [Scripts/Wand/WandEffectDestroyed.cs](../Scripts/Wand/WandEffectDestroyed.cs) | `WandEffectDestroyed.TryEffectLeft` выпускает фаербол и расходует ману. `EffectRight` подрывает снаряды из списка жезла. Вложенный огонёк бомбы в этот список не попадает. |
| [Scripts/Player/Player/PlayerStats.cs](../Scripts/Player/Player/PlayerStats.cs) | `PlayerStats.Hp` и `MaxHp` — источник здоровья. События `HpUpdate` и `IsDied` уведомляют панель и логику возрождения. |
| [Scripts/Player/PlayerController.cs](../Scripts/Player/PlayerController.cs) | `PlayerController.ResetForRespawn` переносит игрока на старт, сбрасывает скорость, поворот камеры, полёт и накопленный ввод. |
| [Scripts/Player/PlayerWandInput.cs](../Scripts/Player/PlayerWandInput.cs) и [Scripts/UI/PauseMenuController.cs](../Scripts/UI/PauseMenuController.cs) | `PlayerWandInput.OnClickKeyE` и `CloseWorkshop` останавливают и восстанавливают время. `ConsumeWorkshopEscape` предотвращает одновременное закрытие мастерской и открытие паузы. `PauseMenuController.Update`, `Pause`, `Resume` и `OnDestroy` согласуют оба меню и возвращают прежнюю скорость игры. |

## Проверки и диагностика

### Что проверено 12 декабря 2026 года

В изолированной копии проекта на Unity 6000.5.6f1 оба итоговых запуска завершились с кодом 0.

| Сценарий | Наблюдаемый результат |
|---|---|
| Лимит в сцене и в новом компоненте | В обоих случаях 20. На тестовой площадке с ускоренным интервалом одновременно появились 20 мечников. Число не выросло до 21. После удаления одного врага счётчик сменился с 20 на 19 и вернулся к 20. |
| Два варианта фаербола | Unity подтвердила ссылку на один и тот же префаб. У переносимого фаербола принудительно обнулили время жизни. Он дождался запала. Летящий снаряд игрока уничтожил другую бомбу до взрыва. |
| Навигация и бой | Пройдены 36 вариантов поворота, проверки препятствий, прыжка, укрытия, удара сверху, стрельбы, отмены подрыва и смертельного попадания. |
| Дополнительный запуск в SampleScene | В сгенерированном мире появились все три типа врагов. При подрыве HP снизилось со 100 до 74 без события добычи. После возрождения жезл израсходовал ману, взрыв игрока в породе вызвал событие добычи. Для наблюдения за всей очередью врагов тест один раз восполнил HP. Проверены открытие мастерской и пауза. |
| Непрерывная погоня | В тестовой сцене игрок переместился на 31 м за спину мечника. Мечник дошёл до закрытого прохода, остался в погоне спустя 4,8 с без видимости и после открытия прохода добрался до игрока. Лучник сократил расстояние между выстрелами. |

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

Успешное завершение даёт код 0 и строку `PASS enemy integration`. Просмотрите журнал также на предмет ошибок движка и сторонних пакетов. Тест проверяет настройки SampleScene, а бой разыгрывает на отдельной площадке. Для проверки в сгенерированной шахте используйте список в конце документа.

| Файл | Что проверяет |
|---|---|
| [Editor/EnemyPlayChecks.cs](Editor/EnemyPlayChecks.cs) — `EnemyPlayChecks` | `Run` проверяет ссылки и лимит в SampleScene, открывает пустую сцену и планирует вход в Play Mode. Статический конструктор подключает обработчик запуска. `Tick` продолжает проверку раз в кадр, следит за тайм-аутом и завершает редактор. `Prefab` загружает префаб по имени. `Require` прерывает тест при нарушении условия. |
| `EnemyPlayChecks`, игровые сценарии | `CheckCapacity` ускоряет появление только в тестовой сцене, ждёт 20 врагов, проверяет отсутствие 21-го и повторное заполнение освободившегося места. `CheckPursuit` перемещает игрока за спину мечника в закрытом тоннеле, проверяет сближение и продолжение погони после открытия прохода. `CheckFireball` сверяет источник вложенного префаба и компоненты двух вариантов. `Combat` проверяет преследование, удар сверху, выстрел и сближение лучника, запал, паузу, уклонение, укрытие, столкновение фаербола, отмену подрыва, удаление вдали и смертельный удар с возрождением. |
| [Editor/EnemyNavigationChecks.cs](Editor/EnemyNavigationChecks.cs) — `EnemyNavigationChecks` | `Run` исполняется в Play Mode. `CheckTurn` проверяет 36 сочетаний ширины, направления, поворота и смещения старта. `CheckLowCeiling`, `CheckJump`, `CheckSpawn` проверяют низкий потолок, прыжок и ограничения появления. `WithFixture` и `Box` создают временную геометрию, `Solve` выполняет поиск, `Require` проверяет результат. |

### Что смотреть в игре

- **Враги не появляются.** Проверьте `player`, массив `spawnOrder`, слой Enemy, наличие коллайдеров мира и видимой площадки в радиусе. В полностью закрытой комнате без места для появления система повторит поиск позже.
- **Враг остановился.** Выделите экземпляр в Scene View с включёнными Gizmos. Если путь перекрыт, враг может ждать у ближайшей доступной точки. Проверьте доступность прохода для капсулы шириной 0,7 м и высотой 1,8 м. Перепад или провал может требовать прыжка.
- **Бомба не взрывается.** Проверьте, что вложенный FireBall активен, на нём остались `BomberExplosion`, `FireBallEffect`, `ExplosionParticles` и `FireBallData`, а игра снята с паузы.
- **Проверка экономики.** В SampleScene дождитесь подрыва рядом с породой. Запас материалов должен остаться прежним. Выстрелите жезлом по жиле и проверьте начисление. После гибели должны сохраниться добыча и монеты.

Проверка лимита подтверждает число одновременно активных врагов. Для оценки производительности на целевом компьютере нужен отдельный замер в Unity Profiler в реальной шахте с полной группой.
