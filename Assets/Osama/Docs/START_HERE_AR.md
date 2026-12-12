# ابدأ هنا

كل شي يخص المتجر في `Assets/Osama`. هذا الملف يوديك للمكان الصح حسب وش تبي تسوي.

| أنت | اقرأ |
|---|---|
| تبي تفهم المتجر كيف يشتغل من أوله لآخره | `Shop_Explained_AR.md` (صفحة وحدة، بدون كود) |
| سلطان: تبي تحط المتجر في سينك | [تركيب المتجر في سينك](#سلطان-تركيب-المتجر-في-سينك) |
| تبي تغير رقم (سعر، وقت، زباين...) | [أبي أغير... وين؟](#أبي-أغير-وين) |
| الكل: تبي تدمج شغلك مع الباقين | [الدمج بدون ما يخرب شي](#الدمج) |
| علي: تبي تربط كودك مع المتجر | [لعلي: وش ياخذ كودنا من كودك، ووين تتصل فينا](#لعلي) |

أي خانة في الـ Inspector وقّف الماوس عليها يطلع لك شرحها (Tooltip). كل الخانات صار لها شرح.

---

## سلطان: تركيب المتجر في سينك

أسهل طريقة تنسخ من سين `Scenes/ShopTest.unity`، لأن كل شي فيه جاهز ومربوط:

1. افتح سينك، واسحب `ShopTest.unity` للـ Hierarchy. كذا يصير السينين مفتوحين مع بعض.
2. من ShopTest حدد هذولي كلهم مع بعض، انسخهم (Ctrl+C)، وحدد سينك والصقهم (Ctrl+V):
   `DayManager`، `ShopManager`، `ShopUI`، `CustomerSpawner`، `Points`، `MinigameScreens`، `Ledger`.
   لو نسختهم مع بعض بضغطة وحدة يبقون مربوطين ببعض. وبعدين احذف `TestNotice` اللي داخل `ShopUI` (الجملة الحمرا حقت التجربة).
3. **اللاعب:** للتجربة حط `Prefabs/ShopPlayer` الجاهز. وللعبة الحقيقية خذ لاعب علي:
   - من سين علي `AliS.unity` انسخ `Player` و `Canvas` **مع بعض** (نفس طريقة الخطوة 2)، و `EventSystem` لو سينك ما فيه واحد. شريط الصحة والستامينا والإنفنتوري كلها داخل `Canvas` ومربوطة باللاعب، ولو نسخت اللاعب لحاله يطلع لك خطأ أحمر كل فريم.
   - على `Player`: Add Component > `PlayerInteraction` و `PlayerCarry`.
   - في `PlayerInput` اللي على `Player` > Events > Interact: احذف اللي فيه (`InteractWithOther.OnInteract`، أو `Movement.OnInteract` لو لاعب علي القديم) وحط `PlayerInteraction.OnInteract`. لو خليت الاثنين كل شي ينضغط مرتين. صناديق علي تنفتح من حقنا عادي.
4. **القطع:** كلها Prefabs، تسحبها من مجلد `Prefabs` للسين:

   | القطعة | وين | وش هي |
   |---|---|---|
   | الكاشير | `Prefabs/CheckoutCounter` | والطابور جاهز فيه |
   | مكان رف | `Prefabs/Shop/ShelfSpot` | فيه خانة **Owned At Start**: لو مفعّلة الرف موجود من أول يوم، ولو لا يتشرى من الدفتر |
   | لوحة OPEN / CLOSED | `Prefabs/Shop/ShopSign` | منها اللاعب يفتح المحل ويقفل. نقطة الأوبجكت فوق (مكان التعليق): حطها تحت عتبة باب محلك عشان تقدر تلف. لو ما حطيت لوحة، المحل يفتح لحاله الصبح. `ShopBuilding` جايب لوحته معه |
   | الدفتر | `Prefabs/Shop/LedgerBook` | اللاعب يفتحه بـ E. حطه على طاولة وخلّ قدامها فاضي (لا كرسي ولا شي يسد). منطقة الضغط أكبر من الكتاب، تكفي نظرة على الطاولة |
   | الميني قيمز | `Prefabs/Minigames/CleaningBench`، `AppraisalDesk`، `Lockbox` | |
   | محلنا كامل | `Prefabs/World/ShopBuilding` | المبنى والأثاث والأوساخ والإضاءة، لو تبيه بدل مبناك |

5. **نقاط الزباين** داخل `Points`: حرك **CustomerSpawn** برا بعيد عن عين اللاعب (منها يجون وفيها يختفون)، و **ShopEntrance** داخل الباب على طول.
6. **الـ NavMesh** (الأرض اللي يمشي عليها الزباين): على الأوبجكت اللي تحته أرضية مرحلتك وجدرانها سوّ Add Component > `NavMeshSurface`، واضغط **Bake**. وكل ما تحرك جدار أو أرضية سوّ Bake من جديد.
7. اضغط Play.

الطاولات (التنظيف، الفحص، الأقفال) والدفتر: لما تضغط E الكاميرا تنتقل لها بنعومة وترجع بنعومة. ما تحتاج تركب شي لهذا، يشتغل لحاله.

اختياري: الشمس والقمر اللي يمشون مع الساعة، والسما والأصوات والأوساخ ونجوم السمعة كلها في الأوبجكت `World` في ShopTest. انسخه بعد، واحذف الشمس اللي في سينك لأن `World` جايب شمسه معه.

---

## أبي أغير... وين؟

كل الأرقام في ملفات داخل `Assets/Osama/Data`. تفتح الملف وتغير في الـ Inspector، ما تحتاج كود. ولو شغّل أسامة **Build Test Scene** ما يمسح أرقامك: البلدر يحط الأرقام بس لما ينشئ الملف أول مرة.

| أبي أغير | الملف | الخانة |
|---|---|---|
| سعر غرض | `Data/Products/<الغرض>` | Base Price |
| ندرة غرض | نفس الملف | Rarity |
| قد إيش الندرة ترفع السعر | `Data/Rarities/<الندرة>` | Price Multiplier |
| سعر الوسخ والنظيف | `Data/Conditions/<الحالة>` | Price Multiplier |
| كم يزيد السعر لما تنظفه | `Data/ShopSettings` | Clean Bonus (1 = النظيف بالكامل ×2) |
| فلوس البداية / رمز العملة | `Data/ShopSettings` | Starting Money / Currency Symbol |
| طول اليوم | `Data/DaySettings` | Real Seconds Per Hour |
| متى يفتح المحل ومتى يقفل | `Data/DaySettings` | Day Start / Night Start |
| كل كم يجي زبون، وكم واحد داخل بنفس الوقت | `CustomerSpawner` في السين | Spawn Interval / Max Customers |
| كيف السمعة تأثر على الزباين | `Data/World/ReputationSettings` | |
| سرعة الزبون، صبره، كم غرض ياخذ | `Data/Customers/<النوع>` | Move Speed / Patience / Min Items, Max Items |
| كم مرة يساوم | نفس الملف | Haggle Chance |
| شكله | نفس الملف | Visual Prefab, Body Color, Mask Color |
| زبون ما يشتري إلا شي معين (شخصيات القصة) | نفس الملف | Is Special + Wanted Products |
| الرفوف: كم تشيل الخانة وكم سعر الترقية | `Data/ShelfTypes/WoodenShelf` | Levels > Stack Size / Cost |
| تطويرات المحل (أرضية، جدران، إضاءة...) | `Data/Upgrades/<التطوير>` | Levels > Cost / Prestige |
| وش يطلع من الصناديق | `Data/Minigames/NightLoot` | Entries (Product + Weight) / Item Count |
| احتمال إن الغرض مزيف | `Data/Products/<الغرض>` | Fake Chance |
| المحل يفتح لحاله الصبح بدل ما اللاعب يفتحه من اللوحة | `ShopManager` في السين | Open By Hand (طفّها) |
| كلمات اللوحة وألوانها | اللوحة `ShopSign` | Open Word / Closed Word / Open Color / Closed Color |
| قد إيش العدسة متسامحة لما تضغط على علامة | `Data/Minigames/AppraisalSettings` | Note Radius |
| الأدوات: قوة التنظيف، الوقت، دقة الوسخ | `Data/Minigames/CleaningSettings` | |
| التثمين، المساومة، الأقفال | `Data/Minigames/AppraisalSettings`، `HaggleSettings`، `LockpickSettings` | |
| ألوان الليل والنهار | `Data/World/WorldLighting` | |
| أصوات الجو | `Data/World/AmbienceSounds` | |
| سرعة تجمع الأوساخ في المحل | `Data/World/MessSettings` | |

**أشياء جديدة** (كليك يمين في مجلد داخل `Data` > Create > Shop):

- **غرض جديد:** Items > Product. عبّ Product Name و Base Price و Rarity، وحط الموديل في **Display Prefab**. بعدها حطه في `NightLoot` عشان يطلع من الصناديق، أو حطه على الأرض: أوبجكت فاضي عليه `PickupItem` وتختار له الغرض في **Product** (الموديل يطلع لما تشغل اللعبة).
- **زبون جديد:** Customers > Customer Type، وبعدين أضفه في `CustomerSpawner` > Customer Types.
- **ندرة / حالة جديدة:** Items > Rarity / Condition. خلّ رقم Tier أو Grade مختلف عن الباقين.


---

<a id="الدمج"></a>
## الدمج بدون ما يخرب شي

**القاعدة:** كل واحد يعدل في مجلده بس: أسامة `Assets/Osama`، علي `Assets/Ali`، جوري `Assets/juri`، سلطان مجلد سيناته. تبي تغير شي في مجلد غيرك (سكربت، Prefab، سين)؟ قل لصاحبه، أو سوّ نسخة منه في مجلدك. والسين ما يندمج: لو اثنين عدلوا نفس السين يخرب، فكل واحد له سينه.

**الترتيب:**
1. أسامة يدمج فرع علي في فرعه `osama-1`، ويضغط **Tools > Shop > Build Test Scene** مرة وحدة، ويجرب `ShopTest` ويرفع.
2. بعدها سلطان ياخذ `osama-1` (أو `main` لو اندمج فيه) ويركب المتجر في سينه بالخطوات اللي فوق.

**بعد أي دمج:**
- افتح يونتي واستنى لين يخلص الاستيراد، وشيك الكونسول ما فيه أحمر، وشغّل `ShopTest`.
- مجلد `Assets/_Recovery` احذفه دايم وما ترفعه. هذي نسخ احتياطية يسويها يونتي لما يطيح، وهي اللي تسوي التعارض.
- لو طلع تعارض في ملف داخل مجلد أحد، خذ نسخة صاحب المجلد.

**فرع علي بالذات (جربناه قبل):** يندمج بدون تعارض إلا `_Recovery`. يونتي بيطلب يعيد التشغيل (علي حط Input على Both)، وبينزّل Animation Rigging و ProBuilder و Yarn Spinner (Yarn يحتاج Git على الجهاز). بعدها لازم Build Test Scene، لأن لاعب المتجر القديم يتجمد مع `Movement` الجديد (يبي الأنيميتر وشريط الستامينا)، والبلدر يبنيه من لاعب علي الجديد. بعد البناء جربنا المشي والطاولات والدفتر، وكلها شغالة بدون أخطاء.

---

<a id="لعلي"></a>
## لعلي: وش ياخذ كودنا من كودك، ووين تتصل فينا

### أشياء في كودك نعتمد عليها (لا تغير اسمها قبل ما تعلم أسامة)

| من كودك | وين نستخدمه | لو تغير |
|---|---|---|
| `IInteractable.Interact()` | كل شي ينضغط عليه في المتجر (الرف، الكاشير، الدفتر...) يطبقه | الكومبايل يخرب |
| `Movement.instance` | قفل اللاعب وقت الميني قيمز، والكتسين | يوقف القفل |
| زر E: `Movement.OnInteract` (القديم) أو `InteractWithOther.OnInteract` (الجديد) | نشيله من E في اللاعب حق المتجر ونحط `PlayerInteraction.OnInteract`، لأن حقنا يلقى الأشياء اللي الكولايدر حقها في ولد، ويطلع النص، ويدعم الضغط المطوّل. صناديقك (`IInteractable`) تنفتح منه عادي | لو بقى الاثنين على E كل شي ينضغط مرتين |
| كل `PlayerInput` في السين | وقت الميني قيمز والدفتر والكتسين نطفيها كلها (حق اللاعب والأسلحة والسكين والإنفنتوري) ونرجعها بعدين، عشان 1-6 و I و R والماوس ما توصل لك | |
| `Camera.main` | كاميرا المحطة تاخذ تاق `MainCamera` وهي شغالة، فالإنفنتوري حقك ما يطيح لما كاميرا اللاعب تطفى | |
| خانة `footStepAudioSource` في Movement (بالاسم، Reflection) | صوت الأغراض اللي في اليد يمشي مع خطواتك | الصوت يمشي بدون تزامن، بدون أخطاء |
| خانة `mainCamera` في Movement (بالاسم) | البلدر يعرف كاميرا اللاعب | يدور أي كاميرا تحت اللاعب |
| أسماء الكلاسات `Pistol` و `MasterGun` (كنص) | `PlayerLock` يطفي السلاح وقت الميني قيمز | السلاح يقعد شغال في الميني قيمز |
| `Pistol` (في البلدر بس) | يشيل المسدس من ShopPlayer | كومبايل البلدر يخرب |
| أسماء الكلاسات `HPBar` و `STBar` (كنص، في البلدر بس) | البلدر يشيل `HPBar` ويطفي `STBar` من نسخة لاعب المتجر، لأن السلايدرز حقتها في الـ Canvas اللي في سينك | خطأ أحمر كل فريم في ShopTest |
| الأكشن ماب `Movement_Normal` والأكشن `Interact` | زر E | E ما يسوي شي في المتجر |
| التاقات `Wood` و `Grass` | أرضيات المحل عشان خطواتك | |

### وين تتصل فينا

| تبي | استخدم |
|---|---|
| تعرف الفلوس / تضيف / تخصم | `ShopManager.instance.Money`، `AddMoney(int)`، `TrySpend(int)`، والحدث `OnMoneyChanged` |
| تعرف لما ينباع شي | `ShopManager.instance.OnSaleCompleted (Customer, int total)` |
| المحل فاتح أو لا | `ShopManager.instance.IsOpen`، `OnOpenChanged` |
| تفتح أو تقفل المحل من كودك (منيو، زر، كتسين) | `ShopManager.instance.TryOpen()` (بالليل ما يفتح ويرجع false)، `SetOpen(false)` يقفله، و `CanOpen` يقول لك تقدر تفتح الحين أو لا. اللوحة تنقلب لحالها |
| الوقت | `DayManager.instance`: `Day`، `Hour`، `Phase`، `IsNight`، والأحداث `OnDayChanged` / `OnPhaseChanged` / `OnMinuteChanged`. وفيه `SkipToNight()` و `SkipToNextDay()` |
| عدو يطيّح غرض في الليل | `PickupItem.Spawn(new ShopItem(product, condition), position, rotation)`. الغرض يطلع على الأرض واللاعب يلقطه ويبيعه في المتجر |
| غرض عشوائي من جدول لوت | `lootTable.Roll()` يرجع `List<ShopItem>` |
| تقفل اللاعب لمنيو حقك | `var lockP = new PlayerLock(); lockP.Lock(freeCursor: true, pauseClock: true);` وبعدين `lockP.Release()`. يطفي الحركة والسلاح ويرجعهم مثل ما كانوا |
| الإنفنتوري حقك | `PlayerCarry` هو المكان الوحيد. فيه `TryAdd(ShopItem)` و `TakeSelected()` و `Items` و `OnChanged`. خلّه يقرأ ويكتب في الإنفنتوري حقك، وباقي المتجر ما يتغير |
| شي جديد ينضغط عليه بـ E | طبّق `IInteractable` (حقك)، ولو تبي نص يطلع وسط الشاشة طبّق `IInteractionPrompt.GetPrompt()` بعد. ولو يبيه ينضغط مطوّل (مثل الكنس) طبّق `IHoldInteractable` |
| كتسين | `CutsceneManager.GetOrCreate().Play(cutscene)`. الشرح في `Cutscene_AR.md` |

كل كودنا في الـ namespace العام، والكلاسات اللي في السين لها قائمة في Add Component > Shop.

---

## لأسامة

- دمج فرع علي: الخطوات في [الدمج](#الدمج).
- البلدرز ما تكتب أرقام إلا لما تنشئ الملف، وبعدها تعبّي الفاضي بس. الاستثناء `CleaningSettings`: لو رفعت `CleaningTuning` في `MinigameBuilder` يكتب أرقام التنظيف من جديد.
- شروحات ثانية: `Shop_Explained_AR.md` (الحلقة كاملة)، `Ledger_Rarity_AR.md`، `Minigames_AR.md`، `ShopWorld_AR.md`، `DaySystem_AR.md`، `Cutscene_AR.md`.
