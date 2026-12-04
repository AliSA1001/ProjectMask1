# نظام المتجر بشكل مبسط

الفكرة كلها بجملة: تلقط أغراض من برا، تحطها على رفوف المحل، الزباين يدخلون ياخذون منها ويوقفون عند الكاشير، وانت تحاسبهم وتكسب فلوس.

## الحلقة خطوة خطوة

1. غرض على الأرض (`PickupItem`). تطالعه يطلع لك اسمه ونوعه وسعره وسط الشاشة، تضغط E يروح ليدك.
2. يدك (`PlayerCarry`). قائمة صغيرة بالأغراض اللي شايلها، الحد 6 وتقدر تغيره من الـ Inspector. آخر شي لقطته هو أول شي تحطه.
3. الرف (`Shelf` و `ShelfSlot`). كل رف فيه خانات. تطالع خانة فاضية وتضغط E يطلع المنتج عليها وتحته بطاقة السعر. ولو طالعت خانة فيها منتج تقدر ترجعه ليدك بنفس الزر.
4. الزبون (`Customer`). يظهر برا، يدخل المحل، يدور خانة فيها شي يبغاه، يوقف قدامها لحظة، ياخذه، ولما يكمل الأغراض اللي يبغاها يروح يوقف في طابور الكاشير. لو ما لقى شي ينتظر شوي ويجرب مرة ثانية، وبعدها يطلع.
5. الكاشير (`CheckoutCounter`). طابور مرتب، الأول فيه ينتظرك. تطالعه أو تطالع الكاشير وتضغط E، تدخل الفلوس ويطلع، واللي وراه يتقدم خطوة.
6. الليل. لما يجي الليل (من `DayManager`) المحل يقفل، ما يدخل زباين جدد، واللي جوا يكملون ويطلعون. الصبح يفتح من جديد.

## من وين تجي الأرقام

- كل منتج له ملف بيانات `ProductSO` في `Assets/Osama/Data/Products`: الاسم، النوع (خردة، دوا، ذخيرة، سلاح، مادة، أثر)، الندرة، السعر الأساسي، والموديل.
- السعر النهائي = السعر الأساسي × الندرة × حالة القطعة لما لقيتها (Filthy 0.45، Dirty 0.7، Clean 1، Pristine 1.35) × التنظيف (كل 10% تنظيف +10%، نظيفة بالكامل ×2) × ختم التثمين (Certified ×1.35، Forgery ×0.4، Doubtful ×0.6). مضاعفات الندرة في ملفات `Data/Rarities` ونسبة التنظيف في `Data/ShopSettings` (`Clean Bonus`).
- كل نوع زبون له ملف `CustomerTypeSO` في `Assets/Osama/Data/Customers`: سرعته، كم غرض ياخذ، كم يصبر في الطابور، وهل يبغى منتجات معينة. الرجل العجوز مثلاً ما يشتري إلا مرآة الملك، ونفس المكان تنحط فيه أغراض المهمات (الأفعى للممرضة، الأميثست للولد).

## الملفات

كلها في `Assets/Osama/Scripts/Shop`:

| الملف | وش يسوي |
|---|---|
| `ShopManager` | الفلوس، مفتوح أو مقفل، ويختار للزبون خانة فيها بضاعة |
| `Player/PlayerInteraction` | شعاع من الكاميرا، يطلع الوصف ويشغل E |
| `Player/PlayerCarry` | اللي في يدك |
| `World/PickupItem` | غرض على الأرض |
| `World/Shelf` و `World/ShelfSlot` | الرف والخانة وبطاقة السعر |
| `World/CheckoutCounter` | الطابور والبيع |
| `Customers/Customer` | عقل الزبون (دخول، رف، أخذ، طابور، انتظار، خروج) |
| `Customers/NavMeshCustomerMover` | حركة الزبون على الـ NavMesh |
| `Customers/CustomerSpawner` | يطلع زباين كل فترة وقت المحل مفتوح |
| `UI/InteractionPromptUI` و `UI/ShopHUD` | نص الـ E، الفلوس، اليد، رسالة البيع |

## لو تبغى تركبه في سين جديد

الأسهل تنسخ الجاهز من سين ShopTest، والطريقة في `START_HERE_AR.md`. وهذي الخطوات لو تبي تسويها بيدك من الصفر:

1. اللاعب: نفس Player حق علي، وحط عليه `PlayerInteraction` و `PlayerCarry`. في `PlayerInput` وجّه حدث Interact إلى `PlayerInteraction.OnInteract` بدل حق علي (`Movement.OnInteract` في لاعبه القديم، `InteractWithOther.OnInteract` في الجديد). لو خليت الاثنين كل شي ينضغط مرتين.
2. كائن فيه `ShopManager` ومعه ملف `ShopSettings`.
3. كاشير من Prefab `CheckoutCounter`، نقاط الطابور جاهزة فيه.
4. رفوف من Prefab `Shelf` بأي عدد ومكان، تسجل نفسها لحالها.
5. `CustomerSpawner` مع نقطة ظهور برا، نقطة دخول جوا الباب، Prefab الزبون، وأنواع الزباين.
6. NavMesh مخبوز على الأرضية والجدران (حزمة AI Navigation).
7. Canvas فيه `InteractionPromptUI` و `ShopHUD` مربوطين بنصوصهم.

سين `Assets/Osama/Scenes/ShopTest.unity` فيه كل هذا جاهز، وتقدر تعيد بناءه من Tools > Shop > Build Test Scene.

## وين تعدل

- منتج جديد: Create > Shop > Items > Product، وحط الموديل في `displayPrefab`.
- زبون جديد أو شخصية قصة: Create > Shop > Customers > Customer Type، شخصيته في `visualPrefab` والأغراض اللي يبغاها في `wantedProducts`.
- طريقة اختيار الزبون للرف: `ShopManager.FindSlotFor`.
- حركة بغير NavMesh: اكتب كلاس يطبق `ICustomerMover` وحطه بدل `NavMeshCustomerMover`.
- الإنفنتوري: `PlayerCarry` هو المكان الوحيد اللي يتغير.
- وش يصير لما ينفد صبر الزبون: `Customer.GiveUp`.
