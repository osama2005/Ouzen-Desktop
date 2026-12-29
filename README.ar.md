# Ouzen Desktop · أوزن ديسكتوب

**Ouzen Desktop 4.1.0 | ويندوز 10/11 (64 بت) · Rust + Java 21 الخالص**

سطح مكتبك بسلاسة ونقاء كامل — مبني بالكامل بلغة **Rust** للنواة والتكامل الأصلي مع ويندوز والمثبّت وباني الإصدارات، و**Java 21 (Swing + Java2D عبر JNI + `jlink`)** للواجهة الرسومية، مع **عدم وجود أي ملفات HTML / CSS / JS / Python / PowerShell / NSIS** في المستودع والحزمة. يضم 4 أقسام متكاملة تحت شريط **Tubelight Navbar** المضيء: **الويدجت**، **سموث (Smooth)**، **بيكو فنس**، و**الإعدادات**.

[تحميل نسخة ويندوز v4.1.0](https://github.com/osama2005/Ouzen-Desktop/releases/tag/v4.1.0) · [English](README.en.md)

![واجهة أوزن ديسكتوب v4.1.0](docs/screens/v4.1.0/Widgets-Dark-AR.png)

## ما الجديد في 4.1.0؟

- **إصلاح جذري لمشكلة التشغيل والإغلاق الفوري على أجهزة ويندوز**:
  - **تطهير متغيرات Java العامة في UCRT (`_putenv_s`)**: تبيّن أن `std::env::remove_var` يمسح جدول Win32 PEB فقط ولا يمسح نسخة `_environ` المخبّأة في `ucrtbase.dll`، ما كان يسبّب فشل `JNI_CreateJavaVM` برمز `-6` (`JNI_EINVAL`) إذا احتوى جهاز المستخدم على `_JAVA_OPTIONS` أو `JAVA_TOOL_OPTIONS` أو `JDK_JAVA_OPTIONS`. يتم الآن تطهيرها في الاثنين (`crates/ouzen-app/src/jni_host.rs`).
  - **دعم كامل للمسارات العربية واليونيكود**: إضافة `<activeCodePage>UTF-8</activeCodePage>` في `desktop.manifest`، واستخدام مسار نسبي نقي `-Djava.class.path=OuzenUI.jar` بعد `set_current_dir` مع بديل أسماء 8.3 القصيرة (`GetShortPathNameW`).
  - **أولوية تحميل مكتبات CRT/JVM المدمجة**: إضافة `JavaRuntime\bin` و`JavaRuntime\bin\server` إلى `PATH` مع `SetDllDirectoryW`، وتحميل `vcruntime140.dll` و`vcruntime140_1.dll` و`msvcp140.dll` و`jli.dll` مسبقًا ثم `jvm.dll` بـ `LOAD_WITH_ALTERED_SEARCH_PATH`.
  - **تشخيص واضح بدل الإغلاق الصامت**: التقاط رسائل Hotspot عبر خطّاف `vfprintf` (`__stdio_common_vsprintf`)، واستخراج تفاصيل استثناءات JNI (`toString()`)، والتقاط `Throwable` داخل `OuzenApp`، مع سجل دوّار `%LOCALAPPDATA%\OuzenDesktop\launcher.log` (256 KB) وخطّاف `panic` ونوافذ `MessageBoxW` ثنائية اللغة.
  - **حدث إيقاظ للنسخة الوحيدة (`Local\OuzenDesktop.Rust.4.Wake`)**: تشغيل البرنامج مجددًا أثناء اختفائه في صينية النظام يوقظ النافذة الأصلية بسلاسة دون تسابق مع Swing، بالإضافة إلى حمايات GDI/`catch_unwind` في ويدجت سطح المكتب، وإعادة محاولة قفل الملفات (15 × 250ms) وتمرير `--dir=` في `ouzen-setup`.
- **فحص تحديثات GitHub الاستباقي ونافذة `UpdatePromptDialog` التفاعلية**:
  - تضمين وحدة **`jdk.crypto.mscapi`** في `JavaRuntime/` لتمكين اتصال HTTPS/TLS الموثوق مع GitHub مباشرةً من بيئة `jlink`، وإضافة مسار بديل **`403`/`429` → `302`** عبر إعادة توجيه صفحة GitHub عند تقييد واجهة API.
  - فحص تلقائي عند التشغيل وكل **6 ساعات**، مع إظهار **نافذة حوار تفاعلية استباقية** (`UpdatePromptDialog`) بتصميم **Brex Obsidian + Subtle Neon + Liquid Glass** تطلب من المستخدم التحديث متى كانت نسخته أقدم، وتضم شارات مقارنة الإصدار والحجم، وملاحظات الإصدار، وسهم اتجاه متجهي (`versionArrow`) يعمل بوضوح في RTL وLTR بدون أخطاء خطوط، وشريط تقدّم حيّ مع التحقق الصارم من **SHA-256** والترقية الصامتة بنقرة واحدة.
  - إذا كانت النافذة مخفية في صينية النظام عند اكتشاف التحديث، تُعرض النافذة فور استعادة البرنامج (`pendingPromptOnShow`).

## الأقسام

| القسم | الاستخدام |
|---|---|
| الويدجت | معرض من 12 ويدجت حيّة + محرّر معاينة بالسحب والتقاط شبكي (`0`/`8`/`16`/`24`) ولوحة خصائص متكاملة والتراجع/الإعادة. |
| سموث (Smooth) | تحكّم صامت كامل في `fursonek/smooth v0.6.0` (`GPL-3.0`) وإعدادات `config.toml` داخل أوزن بدون فتح نافذته الخارجية. |
| بيكو فنس | تفعيل محرّك PecoFence المدمج لترتيب أيقونات سطح المكتب وعرض إعداداته المنسّقة بألوان Brex مباشرة داخل النافذة. |
| الإعدادات | المظهر وشدة النيون والحركة، اللغة والصينية والشبكة، تحديثات GitHub التلقائية (SHA-256)، تشخيص المحركات الثلاثة، والنسخ الاحتياطية. |

## لقطات البرنامج الفعلية

[المعرض الكامل بالعربية والإنجليزية — 17 لقطة فعلية من الإصدار 4.1.0](docs/screens/v4.1.0/README.md).

| نافذة التحديث الاستباقية (AR) | معرض الويدجت (ليلي) |
|---|---|
| ![نافذة التحديث التفاعلية](docs/screens/v4.1.0/Update-Prompt-Dark-AR.png) | ![معرض الويدجت داكن](docs/screens/v4.1.0/Widgets-Dark-AR.png) |
| **إعدادات بيكو فنس الحقيقية المدمجة** | **إعدادات Smooth المدمجة** |
| ![إعدادات بيكو فنس المدمجة](docs/screens/v4.1.0/PecoFence-Active-AR.png) | ![إعدادات Smooth](docs/screens/v4.1.0/Smooth-Dark-AR.png) |

## التنزيل والتثبيت

- [ملف التثبيت EXE](https://github.com/osama2005/Ouzen-Desktop/releases/download/v4.1.0/OuzenDesktop-4.1.0-x64-Setup.exe)
- [النسخة المحمولة ZIP](https://github.com/osama2005/Ouzen-Desktop/releases/download/v4.1.0/OuzenDesktop-4.1.0-x64-Portable.zip)
- [الكود المصدري ZIP](https://github.com/osama2005/Ouzen-Desktop/releases/download/v4.1.0/OuzenDesktop-4.1.0-Source.zip)
- [بصمات التحقق SHA256SUMS.txt](https://github.com/osama2005/Ouzen-Desktop/releases/download/v4.1.0/SHA256SUMS.txt)

عند الترقية من `v4.0.0` أغلق النسخة السابقة من صينية النظام أو شغّل مثبّت `v4.1.0` مباشرةً مع الحفاظ على الإعدادات في `state.json`.

## البناء من المصدر (Rust + Java 21 فقط)

```text
# المتطلبات: Windows x64، Rust (MSVC)، JDK 21 (مع jlink)
cargo run --release -p ouzen-builder
```

## التحقق

بُني الإصدار `4.1.0` على `Windows Server 2025 Datacenter` المستضاف عبر GitHub Actions (تشغيل `52494702178`، Build `26100.34034`)، واجتاز:
- **25 اختبار وحدة** في `ouzen-core` + **2 اختبار** في `ouzen-setup` (بما يشمل تحليل `--dir=` مع علامات الاقتباس).
- **3 مجموعات اختبارات Java 21** في `OuzenUiTests` (`MiniJson` بالعربية، `UpdateService` مع مسار `403 -> 302` والتحقق من SHA-256 ورفض البايتات التالفة، وتصيير Java2D لجميع الواجهات + `UpdatePromptDialog` بوضعَي AR وEN).
- بناء واختبار محرّك **PecoFence** (`1,182` اختبارًا ناجحًا، `0` فشل، `2` متجاهل، وبصمة `embedded.patch` غير المعدّلة: `E5C6A99CA2BACA897297B8007AD20F99F46A488E29EEEDAAEBD874BF23005530`).
- بناء ودمج **`fursonek/smooth v0.6.0`** (`GPL-3.0`) كملف تنفيذي مستقل `SmoothEngine\smooth.exe`.
- تدقيق صارم لعدم وجود أي امتدادات محظورة (`.html`/`.css`/`.js`/`.py`/`.ps1`/`.nsi`/`.bat`/`.cmd`/`.sh`) في المستودع والحزمة.
- اختبار HTTPS/TLS حقيقي من بيئة `jlink` المدمجة (`HTTPS_STATUS=200`, `HTTPS_TAG=v4.0.0`, `HTTPS_TLS_OK`).
- اختبار التشغيل الحقيقي بدون `OUZEN_CHECK_UI=1` (`REAL_LAUNCH_AND_WAKE_SMOKE_OK`): تثبيت صامت في مسار عربي (`smoke-أوزن-410`)، تشغيل من `C:\Windows\System32` مع متغيرات `_JAVA_OPTIONS`/`JAVA_TOOL_OPTIONS`/`JDK_JAVA_OPTIONS` ملوّثة، بقاء الواجهة ظاهرة (`pid=7204`)، إخفاء في الصينية، تشغيل نسخة ثانية وإيقاظ الأولى عبر الحدث المسمّى، سلامة `launcher.log`، وإزالة تثبيت صامتة نظيفة.
- اختبار واجهة حقيقي `OUZEN_CHECK_UI=1` بالعربية والإنجليزية: `PecoFence READY` خلال `766ms`، ارتباط خلال `252ms`، رسم المظهر الموحّد الفعلي (`#000710` / `#FF5900` / `Harmattan` / RTL) خلال `7544ms`، رصد تحديث `v4.2.0` التجريبي، والتقاط **17 لقطة فعلية** (`1008×704`).

لم يُختبر في البيئة المستضافة: الترقية التفاعلية المباشرة من `v4.0.0` على جهاز مستخدم حقيقي، استبدال `Smooth` الفعلي لشريط مهام Explorer، الشاشات المتعددة، اختلاف تعريفات كروت الشاشة، أو قياس FPS/الاستهلاك على عتاد فعلي.

- `OuzenDesktop-4.1.0-x64-Setup.exe` (`45,981,372` بايت) SHA-256: `B995F70DD6AB2E88D62A8D531C9D5DEB8C1F325AA755ACD59C2826CE892DC549`
- `OuzenDesktop-4.1.0-x64-Portable.zip` (`45,425,324` بايت) SHA-256: `E66199F88892664010149D9637FE8EC4D96255E4B0EC6EF1857742D6335E9089`

**قام على المشروع أسامة محمد الحاج.**
