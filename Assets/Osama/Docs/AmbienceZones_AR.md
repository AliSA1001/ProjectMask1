# مناطق الجو (عشب، بخار، دخان، بوش)

فكرتها: تحط صندوق Trigger على المنطقة، وأول ما اللاعب يدخلها تطلع طبقة صورة على الشاشة (عشب قدام الكاميرا، بخار، دخان...) ومعها تأثير على الصورة نفسها (تضليل، لون، سطوع) من Volume عام. يطلع ويختفي بتدرج، وأول ما يطلع من المنطقة يرجع كل شي مثل ما كان.

ما في شي مربوط ولا مركب في المشاهد، الملفات بس جاهزة وانت تركب.

## الملفات

| الملف | وش يسوي |
|---|---|
| `Assets/Osama/Scripts/Shop/Ambience/AmbienceProfileSO.cs` | بروفايل المنطقة: الصورة، الشفافية، التمايل، وقيم الـ post fx |
| `Assets/Osama/Scripts/Shop/Ambience/AmbienceZone.cs` | يتحط على صندوق Trigger في المكان، يشاور على بروفايل |
| `Assets/Osama/Scripts/Shop/Ambience/ScreenAmbience.cs` | العنصر الوحيد اللي يرسم. يسوي صور الطبقات والـ Volume بنفسه بالكود |
| `Assets/Osama/Art/Ambience/amb_grass.png` | عشب قدام العدسة، شفرات حادة بالنص وشفرات مموهة قريبة من الكاميرا |
| `Assets/Osama/Art/Ambience/amb_steam.png` | بخار طالع من الأرض، خيوط غير منتظمة |
| `Assets/Osama/Art/Ambience/amb_smoke.png` | دخان يلف الإطار ويترك النص واضح |
| `Assets/Osama/Art/Ambience/amb_bush.png` | ورق شجر يغطي الحواف مثل ما تكون داخل شجيرة |

الصور 2048×1152 (16:9) بخلفية شفافة، مرسومة عشان تتمدد على الشاشة كلها.

## الاستيراد في Unity

على كل صورة من الأربع:

- Texture Type: `Sprite (2D and UI)`
- Alpha Is Transparency: ✔
- Generate Mip Maps: ✘ (طبقة فل سكرين ما تحتاجها)
- Max Size: 2048، Compression: Normal Quality

## التركيب

1. على كانفس الـ HUD (Screen Space - Overlay) سوي أوبجكت فاضي اسمه `ScreenAmbience` وحط عليه سكربت `ScreenAmbience`. خله **أول وحد** في ترتيب الكانفس عشان نصوص الـ HUD تظل فوق الطبقات.
2. تأكد إن الكاميرا فيها **Post Processing** مفعل (Camera > Rendering > Post Processing ✔)، وإلا بتشتغل الصور بس بدون تأثير الصورة.
3. سوي البروفايلات: كليك يمين في `Assets/Osama/Data` > Create > Shop > Shop World > Ambience Profile. سو أربعة (عشب، بخار، دخان، بوش) وعبيها من الجدول تحت.
4. لكل منطقة: أوبجكت فاضي + `Box Collider` عليه ✔ Is Trigger + سكربت `AmbienceZone`، وحط البروفايل المناسب. مدّ الصندوق على المساحة اللي تبي التأثير فيها.
5. لو منطقتين متداخلات، اللي رقم `Priority` فيها أكبر هي اللي تطلع.

## القيم المقترحة للبروفايلات

نقطة بداية بس، عدلها على ذوقك.

| | عشب | بخار | دخان | بوش |
|---|---|---|---|---|
| Overlay | `amb_grass` | `amb_steam` | `amb_smoke` | `amb_bush` |
| Overlay Alpha | 0.9 | 0.85 | 0.95 | 1.0 |
| Fade In / Out | 0.6 / 1.0 | 1.0 / 1.5 | 0.5 / 1.2 | 0.35 / 0.6 |
| Sway X / Y | 18 / 7 | 26 / 12 | 20 / 10 | 10 / 5 |
| Sway Speed | 0.12 | 0.2 | 0.15 | 0.25 |
| Pulse | 0 | 0.3 | 0.15 | 0 |
| Breath Scale | 0.02 | 0.05 | 0.04 | 0.03 |
| Vignette | 0.25 | 0.2 | 0.45 | 0.6 |
| Vignette Color | أسود | أسود | أسود | أخضر غامق جداً |
| Saturation | +8 | −15 | −35 | −10 |
| Contrast | +4 | −6 | +10 | +6 |
| Exposure | −0.1 | +0.15 | −0.35 | −0.5 |
| Color Filter | أخضر خفيف | أبيض مائل أزرق | رمادي دافي | أخضر مطفي |

## ملاحظات

- عشان تجرب بدون ما تمشي للمنطقة: شغّل اللعبة وحط البروفايل في خانة `Preview` على `ScreenAmbience`، وفضيها عشان يرجع عادي.
- تبي تطلعه من كود أو كت سين: `ScreenAmbience.instance.ShowProfile(profile)` و `HideProfile(profile)`.
- `Global Alpha` على `ScreenAmbience` يضرب كل الطبقات، لو حسيت الشغل ثقيل نزله بدل ما تعدل كل بروفايل.
- البروفايل اللي بدون صورة يشتغل عادي، بس يغير الـ post fx (ينفع لمنطقة جو غامق بدون أي طبقة).
- الطبقات تنعمل بالكود وقت التشغيل، فما بتشوف صور زايدة في الكانفس وانت تحرر المشهد.
