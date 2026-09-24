# Что ещё можно урезать в Web-билде: исследование для 6000.3.x и 6000.6.x

Дата: 2026-09-23. Это **список гипотез для matched-pair экспериментов**, а не каталог рычагов. Ни одна
цифра ниже не измерена на референсном проекте. Чужие цифры получены на других версиях и других
проектах, поэтому по правилу 2 из `AGENTS.md` точкой сравнения они не служат. Они только помогают
расставить приоритеты.

## Насколько можно доверять источникам

Прокси сессии блокировал docs.unity3d.com, discussions.unity.com, unity.com и issuetracker. Поэтому у
каждого утверждения стоит метка:

- **[RN]**: дословно из release notes. Их брали из зеркала `github.com/frarees/unity-changelog`
  (обновлено 2026-09-22; покрывает 6000.3.0f1–6000.3.24f1, 6000.4.x, 6000.5.x, 6000.6.0f1–6000.6.2f1 и
  6000.7.0a1–b1).
- **[SRC]**: прочитано в исходниках. Это UnityCsReference (master, около 6000.7.0b1), Graphics master,
  исходники `com.unity.web.stripping-tool` 1.3.0 из публичного проекта, который вендорит пакет, а также
  Emscripten и Binaryen.
- **[SNIP]**: видно только в сниппете поисковика, сама страница не открывалась.
- **[COMM]**: замер из сообщества, сделан на другой версии и другом проекте.
- **[INF]**: наш вывод, не проверен.

---

## 0. Сначала о том, что 6.3 → 6.6 меняет в уже существующих рычагах

Эти пункты стоит проверить до новых экспериментов: они могут сдвинуть нулевую точку или обесценить
рычаг.

| # | Что изменилось | Где | Чем грозит WebSlim |
|---|---|---|---|
| 0.1 | Emscripten **3.1.38 → 4.0.19** | [RN] с 6000.5.0a8, есть в 6000.5.0f1 и 6000.6.0f1; в 6000.3.x его нет | Меняется весь wasm, а не только набор сабмодулей. [SNIP] Тред «Misinformation in release notes… regarding Emscripten update» (discussions/t/1711760) утверждает, что фактически ехала 3.1.39. **Проверить** `emcc --version` и `wasm-opt --version` в `Data/PlaybackEngines/WebGLSupport/BuildTools/Emscripten` для обеих версий и писать результат в лог сборки. |
| 0.2 | Web Stripping Tool **1.3.0** (2026-04-16): «Added support for Emscripten 4» | [SRC] CHANGELOG. [RN] 6000.3.15f1 и 6000.4.5f1 подняли пакет до 1.3.0, в 6000.5.0f1 и 6000.6.0f1 он 1.3.0 | На 6.6 L2 требует версию ≥ 1.3.0. Профиль 6.3 на 6.6 не подходит ни по таксономии, ни по тулчейну. Это уже учтено. |
| 0.3 | **WebAssembly 2023 включён по умолчанию** | [RN] 6000.5.0f1, 6000.6.0f1 | `StockWasmProfile.Apply` выставляет `wasm2023 = false`. На 6.6 это **уже не «сток»**, а откат дефолта. Нулевая точка должна зависеть от версии, иначе L1 припишет себе заслугу Unity. |
| 0.4 | **Managed Code Variant** (новая Player setting; `PlayerSettings.Get/SetManagedCodeVariant`, дефайны `UNITY_ENABLE_CHECKS` и `UNITY_INCLUDE_INSTRUMENTATION`) | [RN] 6000.6.0f1 | SRP Core теперь решает, стрипать ли debug-шейдеры и ресурсы, по этой настройке, а не по флагу Development Build. Rendering Debugger, Render Graph Viewer и URP debug-обработчики попадают в билд только в вариантах Debug и Checked. **В обеих половинах пары надо фиксировать Release** и писать значение в `SizeReport`. |
| 0.5 | **Встроенный стриппинг Light2D-шейдеров** («Option to enable it can be found in the Renderer2DData asset», плюс фикс для blend styles) | [RN] 6000.6.0f1 | Прямо пересекается с L4. На 6.6 может оказаться, что L4 стал избыточным, как L7 на Core 17.6. Нужна пара: L4 против встроенной опции против обоих вместе. |
| 0.6 | Film Grain: `PostProcessData.filmGrainTex` помечен deprecated, текстуры переехали в `UniversalRenderPipelineFilmGrainResources`, их можно стрипать, если Film Grain не используется | [RN] 6000.6.0f1 | Если стрипперы L3 или будущий рычаг опираются на старое поле, на 6.6 это молча перестанет работать. |
| 0.7 | `UniversalRenderPipelineRuntimeTerrainShaders` стрипаются автоматически при выключенном модуле Terrain. SRP Core больше не зависит от `com.unity.modules.terrain` (6.6) и `com.unity.modules.physics` (6.4) | [RN] | На URP-проекте эти встроенные пакеты теперь можно выключить. См. эксперимент C3. |
| 0.8 | «Fixed broken NameFilesAsHashes» и «Fixed failing builds when building in batchmode and using NameFilesAsHashes» | [RN] 6000.6.2f1 | На 6000.6.0/6.1 batchmode с хешированными именами ненадёжен, и это усиливает правило 1. |
| 0.9 | Code Optimization «Runtime Speed» и «Disk Size» **больше не включают LTO** | [RN] 6000.0.58f1, 6000.2.5f1, 6000.3.0b1 | Старые сравнения DiskSize и DiskSizeLTO до этих версий недостоверны: DiskSize тогда молча делал LTO. |
| 0.10 | В 6.7 появятся **«Maximum Size Reduction» и «… with LTO»**. Unity в среднем называет −28,5 % кода против «Shorter Build Time» ценой +5,25 % frame time. Сам «Disk Size» тоже усилен: в среднем −21,35 % вместо −8,75 % | [RN] 6000.7.0a4+, пока alpha/beta | [SRC] В Stripping Tool 1.3.0 `WasmOpt.cs` сопоставляет Code Optimization с уровнем wasm-opt через `switch`. **У новых значений ветки нет (`default: ""`)**, и после стрипа wasm будет переоптимизирован без `-O`. Когда дойдёт до 6.7, это надо ловить guard'ом. |

---

## 1. Код (wasm): основной резерв

Wasm — самый большой файл референсного билда. Рычаги ниже влияют именно на него.

### C1. `Il2CppCodeGeneration.OptimizeSize` (Full Generic Sharing)

- **Что:** `PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.WebGL, Il2CppCodeGeneration.OptimizeSize)`.
  В UI 6.3+ пункт называется «Optimize for code size and build time» [RN 6000.3.0f1].
- **Механизм** [SRC, `BeeBuildPostprocessor.cs`]: `EnableFullGenericSharing = il2cppCodeGeneration == OptimizeSize`.
  Вместо копии кода на каждый value-type-generic (`List<int>`, LINQ по структурам, `UniTask<T>`)
  генерируется одна общая версия.
- **Статус:** с 0.5.0 L1 выставляет его (`wasmProfile.optimizeCodeSize`). Пара ещё не измерена.
- **Ожидание:** [COMM] у Aras на 6.0.23 шаг «High stripping + Faster (smaller) builds + None exceptions +
  Table» дал 5,6 → 3,8 MB wasm суммарно, не изолированно. Unity рекомендует эту настройку для Web [SNIP,
  web-optimization-player].
- **Риск:** обобщённый код медленнее, [SNIP] примерно на 15 % и больше. Ломались сторонние SDK
  ([sentry-unity#1006](https://github.com/getsentry/sentry-unity/issues/1006)).
- **Проверка:** размер wasm в паре и прогон всех сцен.
- **Кандидат в L1.**

### C2. Managed Stripping Level = High

- **Статус:** с 0.5.0 L1 выставляет его (`wasmProfile.highManagedStripping`). Пара ещё не измерена.

- **Как уровень передаётся линкеру** [SRC]: `High → --rule-set=Experimental`,
  `Medium → Aggressive`, `Low → Conservative`.
- **Что ломается:** рефлексия, `SendMessage`, типы, которые встречаются только в бандлах, цели
  `[SerializeReference]` (становятся null).
- **Addressables** сам пишет `AddressablesLink/link.xml` для типов из своих групп.
- **link.xml внутри пакета не сканируется** [SRC, `AssemblyStripper.cs`]. Пакет должен отдавать
  preserve через `IUnityLinkerProcessor.GenerateAdditionalLinkXmlFile`.
- **Узкие атрибуты** вместо `[Preserve]` на целый тип: `[RequireDerived]`, `[RequireImplementors]`,
  `[RequiredMember]`.
- **Проверка:** пара по размеру плюс полный прогон с `MissingSubmoduleErrorHandling = LogError`.
  Ошибки стриппинга менеджед-кода проявляются только в рантайме.

### C3. Strip Engine Code, аудит «почему модуль в билде» и выключение встроенных пакетов

- **Откуда брать причины** [SRC]:
  - `BuildReport.strippingInfo.includedModules` и `GetReasonsForIncluding(name)` дают рекурсивную
    цепочку модуль → класс → сцена или ассет.
  - То же в машинно-читаемом виде: `UnityLinkerToEditorData.json` (`report.modules[].dependencies[]`
    с полями `name`, `scenes`, `dependencyType`).
- **Модули, которые добавляются в обход анализа достижимости** [SRC, `AssemblyStripper.onCollectIncludedModules`]:
  - **Physics:** `PhysicsBackendStripping` добавляет активный бэкенд из `DynamicsManager.asset`.
  - **Insights:** `InsightsModuleStripping` добавляет модуль, если
    `EngineDiagnosticsSettings.GetInsightsModuleEnabled()`.
  - **UnityAnalytics:** `UnityConnectSettings` добавляет причину «Required by UnityAnalytics».
- **Что изменилось по версиям:**
  - [RN 6.3] PhysX целиком стрипается, если *Project Settings → Physics → GameObject SDK = None* и
    включён Strip Engine Code. Для 2D-проекта это прямой кандидат.
  - [RN 6.4] UnityAnalyticsModule снова можно выключить и застрипать.
  - [RN 6.6] Автоматический стрип Tetgen (LightProbes), если он не используется. IMGUIContainer теперь
    стрипается. «UI Toolkit: Reduced player build size in some cases».
- **Эксперименты:**
  1. Отчёт «почему модуль в билде» по каждому модулю.
  2. Выключить `com.unity.modules.physics` (3D, на URP возможно с 6.4), `terrain` (с 6.6), `ai`,
     `vehicles`, `cloth`, `wind`, `video`, `vr` и `xr`, `umbra`, `unityanalytics`.
- **Что ждать от выключения:** [COMM] Aras и форум пишут, что при уже работающем стриппинге
  выключение модулей почти ничего не даёт. Главная ценность в **принуждении**: случайная ссылка на
  `Rigidbody` не соберётся.
- **Кандидат в новый guard:** падать, если в `includedModules` появился модуль не из allowlist проекта.
  Это ровно философия пакета: рычаг, который тихо перестал платить.

### C4. Input System и uGUI

- **Что известно:** [COMM, Aras, 6.0.23, пустой проект] удаление Input System и Unity UI дало wasm
  3,8 → 1,8 MB после Brotli. Какой из двух тянет движковый код, не выяснено. [COMM] Playgama оценивает
  Input System примерно в 2,4 MB, версия неизвестна.
- **Пары:**
  1. `Active Input Handling = Input Manager (Old)` против Input System. Это реально только если игра
     обходится legacy input; для WebGL-клавиатуры, мыши и тача чаще всего обходится.
  2. uGUI против UI Toolkit, если UI простой. И проверить, что в билд не едут **оба** стека.
- **Уточнение по 6.5+:** Stripping Tool сможет вырезать неиспользуемые части Input System, UI Toolkit,
  IMGUI и Text Editing только если они разбиты на сабмодули [SRC, SubmoduleDefinitions 1.3.0].
  Полное удаление пакета надёжнее.

### C5. «Optimize Code After Stripping» и «Remove Debug Information» (Stripping Tool 1.3.0)

- **Что:** [SRC] с 1.3.0 оба шага можно запускать **без стриппинга сабмодулей**. Это чистый post-link
  проход wasm-opt по финальному wasm.
- **Предупреждение из документации пакета:** опция «drastically increases the runtime». Скорее всего,
  речь о времени самого шага, но возможно и о рантайме. **Выяснить замером.**
- **Официальная рекомендация для релиза:** Remove Debug Information = on, Missing Submodule Error
  Handling = Ignore.
- **Пара:** L2 как сейчас против L2 плюс Optimize Code After Stripping.
- **Почему может окупиться** [INF]: заглушённые сабмодули порождают множество одинаковых функций.
  Duplicate-function-elimination и merge-similar-functions после стрипа должны схлопнуть их.

### C6. Свой проход wasm-opt после `StripFromReport`

- **Что уже делает сборка** [SRC, emscripten `tools/link.py` и `building.py`]:
  - Emscripten запускает wasm-opt на линковке при `OPT_LEVEL >= 2`.
  - `--converge` не передаётся нигде.
  - `-Oz` в Binaryen уже включает DFE, `remove-unused-module-elements` и `merge-similar-functions`.
  - `gufa`, `type-ssa` и `monomorphize` в дефолтный пайплайн не входят и нацелены на WasmGC. Для
    IL2CPP от них ожидается около нуля.
- **Главная зацепка:** [SRC, Stripping Tool `WasmOpt.cs`] для `disksize` и `disksizelto` пакет
  **переоптимизирует с `-Os`, а не с `-Oz`**. Отсюда гипотеза: DiskSizeLTO в Unity — это `-Os`, и
  `-Oz` может ещё что-то дать. Проверить командную строку emcc в `Library/Bee/*.dag` или в editor log.
- **Порядок проверок:**
  1. `wasm-objdump -h Build/X.wasm`. Если выжила custom-секция `name`, например после сборки для
     стриппинга, `--strip-debug --strip-producers` снимет её. Это может быть самый крупный и самый
     безопасный выигрыш.
  2. Запустить:
     ```
     wasm-opt X.wasm -o X.opt.wasm -Oz --converge --strip-debug --strip-producers \
       --mvp-features --enable-mutable-globals --enable-sign-ext \
       [для wasm2023: --enable-bulk-memory --enable-nontrapping-float-to-int --enable-simd --enable-exception-handling]
     ```
- **Ограничения:**
  - Emscripten делает `--strip-target-features`, поэтому **набор фич надо задавать явно**.
    `--enable-all` не использовать: оптимизатор может выпустить инструкции, которые старый Safari не
    исполнит.
  - Запускать только **после** `StripFromReport`, иначе поедут индексы функций и профиль не применится.
  - **Нельзя** `--minify-imports-and-exports`: имена уже минифицированы и зашиты в `framework.js`.
  - Сначала брать wasm-opt из поставки того же редактора, потом пробовать свежий Binaryen. Для
    3.1.38 важна совместимость с legacy EH.
- **Опция через emscriptenArgs:** `PlayerSettings.WebGL.emscriptenArgs` существует и не помечен
  obsolete [SRC]. Можно попробовать `-Oz`, но сначала проверить, что аргумент реально дошёл до emcc.
  [SNIP] Есть issue про регрессию emscriptenArgs при incremental player build.
- **Публичных замеров wasm-opt поверх Unity-вывода не нашлось.**

### C7. `--generic-virtual-method-iterations`

- **Как задать:** `PlayerSettings.SetAdditionalIl2CppArgs("--generic-virtual-method-iterations=1")`
  или env `IL2CPP_ADDITIONAL_ARGS`.
- **Эффект:** уменьшает генерацию кода для generic virtual methods, который «never be called» [SNIP].
- **Риск:** `ExecutionEngineException` в рантайме на невыписанном вызове.
- **Проверка:** пара и полный прогон.

### C8. IL2CPP Compiler Configuration = Master

- Используется в «minsize»-сборках JohannesDeml ([UnityWebGL-LoadingTest](https://github.com/JohannesDeml/UnityWebGL-LoadingTest))
  и Aras. Дешёвая пара.

### C9. Графические API и потоки

- **WebGPU:** если в списке `PlayerSettings.GetGraphicsAPIs(BuildTarget.WebGL)` стоят **и** WebGL2,
  **и** WebGPU (в 6.6 WebGPU вышел из experimental), едут оба бэкенда и оба набора шейдерных
  вариантов.
  - [COMM, JohannesDeml] WebGPU *вместо* WebGL2 даёт ±0,2 MB. Дорого именно сочетание обоих.
  - Выключить Auto Graphics API и оставить только нужный.
- **Потоки:** `threadsSupport = false`, если Burst или native jobs не нужны.
- **Wasm64 (6.6):** выключен. [SNIP] Он увеличивает код.

### C10. Гигиена C#-кода

Что искать в коде в первую очередь. Список дорогих областей BCL подсказывают сабмодули Stripping Tool
1.3.0: Unity вынесла их потому, что они крупные [SRC].

- **Newtonsoft.Json** (свой сабмодуль с 1.1.0) → `JsonUtility` или сериализатор на source generation.
  `System.Text.Json` на Mono BCL недоступен.
- **`async Task`** → coroutines или `Awaitable`. [COMM, gamedev.center] Один async-метод на `Task`
  стоит около 12,9 KB, на UniTask около 7 KB, и каждая state machine — отдельный код.
- **LINQ по value types**, `System.Xml`, `Regex`, `DateTime.Parse`, `DateTimeOffset`, `TimeZoneInfo`,
  `System.Data`, `System.Net`, `System.ComponentModel`, `System.Dynamic`, `System.Numerics`.
- **Globalization:** на Web ICU-файл не отгружается, культурные таблицы Mono линкуются в libil2cpp
  [SRC и INF]. Рычаг здесь — сабмодули Stripping Tool (`DateTimeParse`, `TimeZoneInfo`), а не
  InvariantGlobalization: такого переключателя на этом пути нет.
- **`Il2CppSetOption(NullChecks/ArrayBoundsChecks, false)`:** при `exceptionSupport = None` почти
  наверняка ничего не даёт. [SNIP] Эти проверки эмитятся только при Full exceptions. Проверить
  `grep -c NullCheck il2cppOutput/cpp/*.cpp`, прежде чем тратить время.
- **Инструменты атрибуции кода:**
  - `ls -S Library/Bee/artifacts/WebGL/il2cppOutput/cpp/`: крупные `Generics*.cpp` и
    `GenericMethods*.cpp`.
  - `Library/Bee/artifacts/WebGL/ManagedStripped/*.dll`.
  - `il2cppOutput/Symbols/MethodMap.tsv`: функция → сборка.
  - Дамп зависимостей линкера: перезапустить rsp из `Library/Bee/artifacts/rsp` с
    `--enable-report --dump-dependencies` → `linker-dependencies.xml.gz`, объясняет «кто пометил что».
  - **twiggy** (`top`, `dominators`, `paths`, `diff`), **wasm-objdump -x**, **bloaty -d sections**.
    Работают на сборке с `debugSymbolMode = Embedded`, где есть секция `name`, или с
    `emscriptenArgs += " --profiling-funcs"`.

### C11. Advanced Text Generator и UI Toolkit

- [SNIP] Advanced Text Generator (HarfBuzz, ICU, FreeType) при включении тащит `icudt73l`, около
  4,8 MB. В TMP-only проекте убедиться, что он выключен.
- Со Stripping Tool 1.1.0 у него есть свой сабмодуль.
- [SNIP] Шрифт темы UI Toolkit по умолчанию раздувает wasm heap. Это память, а не загрузка.

---

## 2. Данные и ассеты

### D1. URP: `stripUnusedPostProcessingVariants`

- [SRC] Поле `m_StripUnusedPostProcessingVariantsAndResources` в `URPShaderStrippingSetting`,
  **по умолчанию false**. Стрипает не только варианты, но и **ресурсы** пост-процессинга. Решает по
  VolumeProfile'ам проекта.
- [COMM, Aras 6.0.23] Только текстуры film grain занимали около 2,7 MB в несжатом виде.
- На 6.6 учитывать пункт 0.6 и фикс «build no longer treats every volume feature as always active»
  [RN].
- **Проверка:** guard по `packedAssets`, текстуры FilmGrain и BlueNoise не должны ехать. Готовый
  кандидат в рычаг с настоящим deny-list.

### D2. Graphics Settings и Build Profile

[SRC] Эти поля переопределяются и в `BuildProfileGraphicsSettings`.

- **`m_VideoShadersIncludeMode`** по умолчанию `Always` → «Don't include», если VideoPlayer не
  используется. Это был один из шагов Aras.
- **`m_BrgStripping`** по умолчанию `KeepIfEntitiesGraphics`. На WebGL2 GPU Resident Drawer
  недоступен, так что проверить, что нигде не выставлено «Keep All».
- **`m_AlwaysIncludedShaders`** и **Preloaded Shaders**: вычистить всё лишнее.
- **`m_LightmapStripping` и `m_FogStripping`** → Custom, оставить только используемые режимы. Для 2D
  без тумана и лайтмапов это отключение всех режимов.

### D3. URP asset: фичи и варианты

- [SRC, `ShaderScriptableStripper.cs`] Варианты стрипаются только если фича выключена **во всех**
  URP asset'ах, которые попадают в билд.
- Проверить каждый Quality level на Additional Lights, Forward+, Light Cookies, Soft Shadows, HDR,
  LOD Cross-Fade, SSAO, Decals, Rendering Layers.
- Лишний URP asset в Quality Settings держит варианты за всех. Проверить `shaderVariantLogLevel`.
- [SNIP, 6.3+] **Shader Build Settings / Keyword Declaration Overrides**
  (`Shaders.ShaderBuildSettings.KeywordDeclarationOverride`, на уровне проекта и Build Profile)
  позволяют переопределить `multi_compile` → `shader_feature` или `dynamic_branch` либо убрать набор
  ключевых слов целиком. Есть известный баг с разными формами пустого ключевого слова.
- [RN 6.5.6 и 6.6] «Strip early subshaders if the RenderPipeline tag does not match». Это новый
  встроенный стрип, учитывать в паре.

### D4. Текстуры

- **Форматы на Web:**
  - [SRC] `EditorUserBuildSettings.webGLBuildSubtarget`: `Generic`, `DXT`, `ETC2`, `ASTC`.
  - `overrideTextureCompression` может форсировать `ForceNoCrunchCompression` для сравнения.
  - [SNIP] Unity для мобильного Web рекомендует ASTC 8×8 и ETC2 как fallback; «ETC crunch даёт
    минимальный размер».
- **Crunch против Brotli** [INF]:
  - Crunch уже энтропийно сжат, Brotli поверх почти ничего не добавит.
  - Обычный DXT, ETC2 или ASTC Brotli сжимает заметно.
  - Сравнивать надо «crunch + Brotli» с «plain + Brotli» по байтам `.data.br`. Это чистая пара.
- **Sprite Atlas и 2D:**
  - Tight Packing, минимальный Padding.
  - `Max Texture Size` на Web-вкладке по факту использования.
  - Выключить Generate Mip Maps и Read/Write.
  - В Addressables прогнать анализ «Check Duplicate Bundle Dependencies»: атлас дублируется между
    группами.
- **KTX2 и Basis** (KtxUnity или glTFast-ktx): транскодер стоит сотни KB. Для 2D-билда размером
  6,7 MB, где доминирует wasm, скорее всего проигрыш [INF].
- **Dual build DXT + ASTC** байты не уменьшает, зато убирает распаковку в RGBA32 на мобильных.

### D5. Аудио

- [SNIP] На Web клипы импортируются как **AAC**. Vorbis-настройка на Web-вкладке ничего не решает.
- Рычаги: Force To Mono, Override Sample Rate (22050 или 11025 для SFX), Quality.
- Музыку можно стримить по URL (`UnityWebRequestMultimedia.GetAudioClip`), тогда она уходит из
  `.data`.
- AAC уже сжат, Brotli поверх почти не помогает.

### D6. Шрифты

- **TMP Settings (в Resources):**
  - Держат LiberationSans SDF, EmojiOne sprite asset (и шейдер TMP_Sprite) и fallback'и.
  - Обнулить `defaultSpriteAsset` и шрифт по умолчанию.
  - Удалить «Examples & Extras»: [COMM] их `Resources` тащат 9 SDF-шрифтов и 19 материалов.
- **Статический атлас:** выключить «Include Font Data» у исходного TTF, если атлас статический.
- **Subsetting самого TTF**, если нужен динамический: `pyftsubset --text=… --layout-features='kern,liga'`.
  [SNIP] Это описано в мануале UI Toolkit.
- Хорошо дополняет L6.

### D7. Аудит Resources

- `BuildReport.packedAssets[].contents[]` (`sourceAssetPath`, `packedSize`): отсортировать по
  размеру и для каждого ассета ответить «кто держит».
- Кандидаты: Input System `DefaultInputActions` и project-wide actions (preloaded asset), Localization
  settings, TMP Essentials.
- В README это записано как Known gap «There is no analyser». Автоматизированный отчёт «Resources
  folders in packages» и «top-N packed assets with referrer» — естественный следующий инструмент.

### D8. Меши и анимация (для 2D второстепенно)

- `ModelImporter.meshCompression`, `PlayerSettings.stripUnusedMeshComponents`, Vertex Compression.
- Anim Compression = Optimal есть только у импортированных клипов. У нативных `.anim` рычаг один:
  удалить лишние кривые и ключи.
- [RN 6.6] Build usage data больше не несёт vertex channels и bone weights. Project Auditor теперь
  ищет неиспользуемые каналы.

---

## 3. Доставка: не размер файлов, а байты первой загрузки

### L1. `PlayerSettings.WebGL.progressiveAssetLoading` (6.6)

- [SRC] `NativeProperty("WebProgressiveAssetLoading")`. [RN] Скачивает ассеты по сценам, а не всё до
  старта.
- [RN 6000.7.0a3] Файлы данных переехали в `Build/`.
- Общий размер это не уменьшает, **первую загрузку** уменьшает.
- Взаимодействие с Data Caching, Addressables и нашим guard'ом не документировано. Сначала проверить,
  что `packedAssets` в BuildReport по-прежнему полон.

### L2. Addressables

- **Маленькая boot-сцена:** всё остальное в remote-группы.
- **Сжатие бандлов:**
  - [SNIP] На Web нет LZMA-кэша, Unity советует LZ4 плюс серверный Brotli.
  - [INF] Несжатые бандлы с серверным Brotli обычно меньше по трафику, чем LZ4 + Brotli. Это пара.
- **Каталог:** [SNIP] бинарный каталог (1.21.8+) на диске может быть больше JSON.
- **[RN 6.5]:** извлечение type tree из бандлов «to reduce their size». Это прямой кандидат для
  remote-групп.

### L3. Перекомпрессия

- **Brotli:**
  - Выяснить качество и окно, с которыми Unity 6 жмёт Brotli: `brotli -d`, затем
    `brotli -q 11 -w 24`, сравнить. Окно 24 помогает на файлах больше 4 MB, то есть на wasm.
  - **Никогда** не использовать `--large_window`: браузеры такой поток не декодируют.
  - Путь: `compressionFormat = Disabled`, `decompressionFallback = false`, свои `.br` плюс заголовки
    на сервере.
  - Если fallback включён, лоадер ждёт Unity-формат с маркером-комментарием.
- **zstd:** Chrome 123+, Firefox 126+, Safari с 26.3. По байтам обычно проигрывает Brotli q11, так что
  выигрыш только в CPU. Окно больше 8 MB запрещено RFC 9659, `--long` и `--ultra -22` ломают
  декодирование. **Не рычаг размера.**

### L4. Compression Dictionary Transport (`dcb`/`dcz`) для обновлений

- **Поддержка:**
  - Chrome и Edge 130+.
  - Firefox 145 за флагом.
  - Safari нет, хотя [SNIP] в WebKit около 2026-09-16 влит PR на декодирование.
- **Идея:** прошлый `X.wasm` становится словарём для нового, и повторные посетители качают дельту.
  Хорошо сочетается с `nameFilesAsHashes`.
- **Цена:** нужен сервер или CDN с поддержкой, например бета Cloudflare. Рычаг хостинга, а не билда.

### L5. Прочее

- **Minimal template:** экономит килобайты.
- **`dataCaching`:** wasm не кэширует, для wasm работает HTTP-кэш. С `nameFilesAsHashes`
  `cacheControl` может отвечать `immutable`.
- **`decompressionFallback`:** уже разобран в README.

---

## 4. Что пробовать не стоит (и почему)

| Идея | Почему нет |
|---|---|
| `-sMINIMAL_RUNTIME` | Лоадер Unity построен вокруг объекта `Module` |
| `-sFILESYSTEM=0` | Unity использует MEMFS для data и IDBFS для PlayerPrefs и кэша |
| `--closure 1` | `framework.js` и `.jslib` не Closure-safe. Потолок выигрыша — размер `framework.js` |
| `wasm-split`, lazy wasm | Вторичный модуль грузится синхронно, на main thread так нельзя. Нужен форк JS Unity |
| `wasm-metadce` вторым проходом | Emscripten его уже делает. IL2CPP вызывает почти всё через таблицу, а таблица — root |
| `-sMALLOC=emmalloc` | Экономит несколько KB и рискует паттерном аллокаций Unity |
| `--gufa`, `--type-ssa`, `--monomorphize` | Нацелены на WasmGC. На IL2CPP около нуля, monomorphize может раздуть |
| KTX2 и Basis для 2D на 6–7 MB | Транскодер съест выигрыш |
| cpp2better | [SNIP] Web не поддерживает |
| Wasm64 | Увеличивает код, не работает в Safari |
| zstd вместо Brotli | Байты не уменьшаются |
| `Il2CppSetOption(NullChecks)` при `exceptionSupport = None` | Проверки и так не эмитятся (проверить grep'ом) |

---

## 5. Предлагаемый порядок экспериментов

Каждый шаг — отдельная matched pair на **одной** версии редактора; 6000.3.24f1 и 6000.6.2f1 меряются
по отдельности. Правило 1 соблюдается: `Build succeeded` в логе, а не exit code.

| Шаг | Эксперимент | Версии | Ожидание [INF] | Риск |
|---|---|---|---|---|
| 1 | Нулевая точка с учётом версии: wasm2023 (0.3), Managed Code Variant = Release (0.4), версии emcc и wasm-opt в логе (0.1) | обе | 0, но без этого остальное недостоверно | нет |
| 2 | `wasm-objdump -h` финального wasm: есть ли `name` и `producers` → `--strip-debug` | обе | от 0 до крупного | нулевой |
| 3 | `Il2CppCodeGeneration.OptimizeSize` (C1) | обе | заметный на коде с generic'ами | производительность, SDK |
| 4 | Managed Stripping High (C2) | обе | заметный | рантайм-ошибки рефлексии |
| 5 | Отчёт по модулям движка (C3) → Physics SDK None, выключить лишние встроенные пакеты | обе, Physics SDK с 6.3, terrain с 6.6 | от малого до среднего | компиляция упадёт, если модуль нужен (это хорошо) |
| 6 | Input System → Input Manager; uGUI и UI Toolkit не вместе (C4) | обе | потенциально самый крупный | переписать ввод и UI |
| 7 | `stripUnusedPostProcessingVariants = true` (D1) + Film Grain на 6.6 | обе | до сотен KB в data | эффекты, которые включаются только из кода |
| 8 | Video shaders «Don't include», BRG Strip All, Lightmap и Fog Custom (D2) | обе | малый | нет, если фич нет |
| 9 | Stripping Tool: Optimize Code After Stripping (C5) | 6.6 (1.3.0), 6.3.15+ | от малого до среднего | время сборки |
| 10 | Свой `wasm-opt -Oz --converge` после стрипа, `-Oz` через emscriptenArgs (C6) | обе | несколько % wasm | фичи wasm, совместимость |
| 11 | L4 против встроенного Light2D stripping в Renderer2DData (0.5) | 6.6 | L4 может обнулиться | нет |
| 12 | `--generic-virtual-method-iterations=1`, Master (C7, C8) | обе | малый | EEE в рантайме |
| 13 | Crunch против plain под Brotli; атласы, аудио, TMP Settings (D4–D6) | обе | зависит от контента | качество |
| 14 | Перекомпрессия `brotli -q 11 -w 24` (L3) | обе | 0–3 % | хостинг |
| 15 | `progressiveAssetLoading` (L1) | 6.6 | только первая загрузка | совместимость с guard |
| 16 | Ветка на 6.7 beta: Maximum Size Reduction (0.10) | 6.7 | Unity заявляет в среднем −28,5 % кода | wasm-opt маппинг Stripping Tool 1.3.0 |

## 6. Кандидаты в рычаги и инструменты пакета

- **Расширить L1** (или завести новый рычаг):
  - Il2CppCodeGeneration и ManagedStrippingLevel, вместе со snapshot'ом «до» в стиле `WasmProfile:`.
  - Для 6.6 зафиксировать ManagedCodeVariant = Release.
- **`StockWasmProfile` с учётом версии:** wasm2023 = true на 6000.5+.
- **Guard по модулям:** allowlist модулей движка, сверка с `BuildReport.strippingInfo.includedModules`,
  в сообщении цепочка `GetReasonsForIncluding`. Это закрывает часть Known gap «There is no analyser».
- **Guard для постпроцессинга:** deny-list на ресурсы FilmGrain и BlueNoise при
  `stripUnusedPostProcessingVariants`.
- **Шаг после L2:** `--strip-debug` и опционально `-Oz --converge` с явным набором фич. Проверка по
  байтам wasm, как у L2.
- **Отчёт:** версии emcc и wasm-opt, `progressiveAssetLoading`, `ManagedCodeVariant`, графические API,
  `threadsSupport` добавить в `SizeReport._AppendHeader`.
- **6.6:** читать отчёты из `Library/BuildHistory` (`BuildReport.LoadReport()`). Новое окно Build
  Analysis stripping info не показывает.

## Источники (основные)

- Release notes Unity (зеркало): https://github.com/frarees/unity-changelog, оригиналы по шаблону
  `https://unity.com/releases/editor/whats-new/<version>`
- UnityCsReference: https://github.com/Unity-Technologies/UnityCsReference (`PlayerSettingsWebGL.bindings.cs`,
  `BeeBuildPostprocessor.cs`, `AssemblyStripper.cs`, `StrippingInfo.cs`)
- URP-стрипперы: https://github.com/Unity-Technologies/Graphics (`ShaderScriptableStripper.cs`,
  `URPShaderStrippingSetting`)
- Web Stripping Tool 1.3.0 (исходник и CHANGELOG, копия в
  https://github.com/twlgamesbr/Unity_Linux_LLM/tree/main/Packages/com.unity.web.stripping-tool)
- Emscripten `tools/link.py` и `tools/building.py`, Binaryen `src/passes/pass.cpp`
- Aras Pranckevičius, «Unity 6 web build size»: https://gist.github.com/aras-p/740c2d4f9977ce92b7de72b1394dd365
- JohannesDeml, UnityWebGL-LoadingTest: https://github.com/JohannesDeml/UnityWebGL-LoadingTest
- Документация Unity (только сниппеты): `web-optimization-player.html`, `web-optimization-c-sharp.html`,
  `web-optimization-mobile.html`, `webgl-texture-compression.html`, `build-analysis-window-reference.html`
- MDN browser-compat-data (`Content-Encoding`), RFC 9659, WICG compression-dictionary-transport
- twiggy https://github.com/AlexEne/twiggy, bloaty https://github.com/google/bloaty
