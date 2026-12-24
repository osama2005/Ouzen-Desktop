# مدير ملفات أوزن / Ouzen File Manager

قسم مستقل داخل التطبيق مستوحى من أسلوب [rustyfiles](https://www.rustyfiles.com/) الحديث في تصفّح الملفات، وليس نسخة من برنامجه أو شعاره. لا يحتوي هذا القسم على سورس rustyfiles أو موارده أو ملفه التنفيذي، ولا يغيّر مستكشف ويندوز الافتراضي أو سجل النظام.

- تبويبات مستقلة (حتى ثمانية لكل جزء) وعرض مجلدين في وقت واحد، وأماكن مثبتة تُحفظ محليًا.
- مسار قابل للكتابة، تنقّل بالمجلدات السابقة/التالية والمجلد الأعلى، تصفية أسماء الملفات، وفرز الاسم والتاريخ والحجم.
- قوائم WinUI افتراضية العناصر مع حد 4,000 نتيجة و30,000 اسم في المجلد الواحد. القراءة تعمل في الخلفية ويمكن إلغاء طلب العرض؛ التصفية ضمن الأسماء الثلاثين ألفًا فقط؛ استخدم مستكشف ويندوز للمجلدات الأكبر.
- معاينة النصوص UTF-8 (256 KiB)، الصور الشائعة (16 MiB)، والصفحة الأولى من PDF (24 MiB). لا تُنفّذ الملفات في المعاينة.
- نسخ ملفات ومجلدات محلية دون استبدال، ونقل وإعادة تسمية داخل القرص نفسه دون استبدال. نسخ المجلد محدود بـ30,000 عنصر ويُحضّر نسخة مرحلية قبل إظهار الوجهة؛ قد تبقى نسخة مرحلية إذا أُغلق التطبيق بالقوة.
- يمكن التراجع عن آخر نقل/تسمية لملف لا يتجاوز 64 MiB إذا كانت هويته في ويندوز ووقت تعديله ومحتواه الرئيسي ما تزال مطابقة والموقع القديم فارغًا. لا يوجد تراجع مزعوم لنسخ المجلدات أو حذفها.
- إرسال ملف عادي على قرص ثابت إلى سلة محذوفات ويندوز عبر واجهة النظام. لا يوجد أمر حذف نهائي؛ ألغِ تحذير ويندوز إذا تعذّر إرسال الملف للسلة.

يدعم القسم الأقراص المحلية فقط ولا يتبع وصلات NTFS أو المجلدات السحابية الوهمية. لا يشمل هذا الإصدار الشبكات، أرشيفات التصفح، فهرسة الجهاز بالكامل، تحويل الملفات، تبادل الملفات بين الأجهزة، أو إضافة نظام تشغيل مستقل. لا توجد ادعاءات بأن أداءه يطابق تطبيق rustyfiles؛ يلزم اختبار كل عملية على ويندوز.

## English

A standalone, local-first file-management page within Ouzen. The idea is inspired by rustyfiles; no third-party source, assets, binary or branding is incorporated. It does not change Windows Explorer defaults, registry or shell. It provides bounded virtualized asynchronous folder lists, tabs, dual panes, local pins, breadcrumb/path navigation, name filtering and sorting, bounded text/images/first-page PDF previews, staged no-overwrite copies, same-volume moves/renames and limited verified undo. Native Windows Recycle Bin is offered for regular files on fixed local drives; no permanent delete command. Links, cloud placeholders, network shares, cross-drive move, bulk actions, archive browsing, full-device search and transfer add-ons are outside the current scope.

## بوابات التحقق قبل نشر 1.7.0 / Release gates

1. Build the exact reviewed commit on Windows x64, run the existing 1.6 regression suites and `dotnet run --project Ouzen.Desktop.Tests/FileManagerFixtures -c Release` (local filesystem fixtures, no real user data).
2. On separate fresh interactive Windows-hosted runners, extract the same exact candidate portable ZIP, verify its SHA-256, then run `powershell.exe -NoProfile -File Ouzen.Desktop.Tests/FileManagerExternalCheck.ps1 -App <extracted app> -Language en` and again with `-Language ar` on a **different** fresh runner/profile. The probe uses normal app UIA controls and only temporary synthetic files. Before actual file actions it verifies both completed folder paths, and accepts only exact synthetic source/destination confirmation text. The recycle gate checks actual native bin membership; never accept a permanent-delete warning.
3. In another fresh PowerShell 7 hosted Windows runner run `Ouzen.Desktop.Tests/FileManagerWindowsCheck.ps1 -App <extracted app>` for the independent app UI screenshot harness, English/Arabic single/dual panes and native service fixture.
4. Confirm normal install and upgrade from public 1.6.0 preserve prior user preferences and original data, installer/portable checksums, and the existing PecoFence lifecycle; verify the actual RTL mirrored layout and responsive scrolling. Hosted Windows Server results must not be presented as a physical Windows 10/11 test. No final publication until these pass; keep 1.6.0 the download link until then.


## إعادة التسمية الجماعية · Batch rename (1.9.0)
حدد ملفات محلية عادية ظاهرة، اختر قاعدة البادئة/اللاحقة والتبديل أو الترقيم، ثم عاين الأسماء قبل اعتمادها. الحد الأقصى 64 ملفًا، و64 MiB لكل ملف، و128 MiB إجمالًا. يرفض التعارضات والتبديل بين الأسماء وتغيير حالة الأحرف وحدها. التراجع خلال الجلسة مشروط ببقاء الملفات بلا تغييرات؛ لا يكتب فوق ملف لاحق. احتفظ بنسخة من ملفاتك المهمة.

Select visible local regular files, choose prefix/suffix, replacement or numbering, and preview targets before applying. Up to 64 files, 64 MiB each, 128 MiB total. Rejects collisions, swaps and case-only renames. Session undo is conditional on unchanged files; it does not overwrite a later file. Back up important data.
