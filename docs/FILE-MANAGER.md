# مدير ملفات أوزن 1.10.0 / Ouzen File Manager

[الرئيسية](../README.md) · [الدليل العربي](../README.ar.md) · [معرض الصور](screens/v1.10.0/README.md)

قسم مستقل داخل أوزن مستوحى من فكرة تصفّح الملفات الحديثة في rustyfiles، دون نقل مكوناته أو موارده أو شعاره. لا يغيّر مستكشف ويندوز الافتراضي أو سجل النظام. ترتيب 1.10 يجمع الأوامر والتنقل، ويوضح التبويب والجزء النشط والعنصر المحدد والتحميل والنتائج الفارغة، بأحجام ملفات مقروءة بوحدات B/KiB/MiB/GiB; المسار يبقى LTR حتى في العربية. عرض الجزءين يتجاور في النوافذ الواسعة ويرتب عموديًا عند الحاجة.

![مدير الملفات بجزء واحد · AR](screens/v1.10.0/Files-single-AR.png)
![مدير الملفات بجزأين · AR](screens/v1.10.0/Files-dual-AR.png)

1. اختر مجلدًا محليًا أو مكانًا سريعًا، أو اكتب المسار. افتح «الأقراص والمجلدات المثبتة» للمثبتات (حتى 32)، والتبويبات (حتى 8 لكل جزء) للانتقال المستقل.
2. استخدم جزءًا أو جزأين وحدّد الجزء النشط قبل إجراء النسخ أو النقل. استخدم الرجوع/التقدم/الأعلى. زر فتح في مستكشف ويندوز للمجلدات الأكبر.
3. فرز وتصفية أسماء ونوع/حد حجم/تاريخ تعديل؛ قراءة محلية غير متزامنة قابلة للإلغاء، حتى 4,000 نتيجة و30,000 اسم في المجلد. لا تفهرس الجهاز.
4. معاينة نصوص UTF-8 (256 KiB)، صور شائعة (16 MiB)، والصفحة الأولى من PDF (24 MiB)، لا تشغّل الملفات في المعاينة. فتح ملف تنفيذي أو اختصار يحتاج تأكيدًا.
5. نسخ محلي دون استبدال ومجلدات حتى 30,000 عنصر بنسخة مرحلية، ونقل/تسمية في القرص نفسه دون استبدال. الإلغاء لا يعكس المكتمل، والإغلاق القسري قد يترك النسخة المرحلية.
6. تراجع عن نقل/تسمية ملف حتى 64 MiB عند تطابق هويته ومحتواه ووقت تعديله وخلو الموقع القديم. سلة محذوفات ويندوز للملفات العادية على الأقراص الثابتة فقط؛ لا حذف نهائي، ألغ تحذير ويندوز إن لم يستطع الإرسال للسلة.

**إعادة التسمية الجماعية:** حدد ملفات محلية عادية ظاهرة، عاين قاعدة البادئة/اللاحقة/الاستبدال/الترقيم ثم اعتمد. حتى 64 ملفًا، 64 MiB لكل ملف، 128 MiB إجمالًا؛ يرفض التعارضات والتبديل وتغيير حالة الأحرف وحدها. التراجع في الجلسة محروس، ولا يكتب فوق ملف لاحق. احتفظ بنسخ الملفات المهمة.

![معاينة إعادة التسمية الجماعية · AR](screens/v1.10.0/batch-preview-AR.png)

الأقراص المحلية فقط؛ لا يتبع وصلات NTFS أو ملفات سحابية وهمية. لا شبكات أو نقل عبر أقراص أو تصفّح أرشيفات أو فهرسة شاملة أو تحويل/تبادل ملفات. لا ادعاء بأن الأداء يطابق تطبيقًا آخر.

## English

The local file workspace is inspired by the idea of modern file navigation, with no third-party rustyfiles code/assets/branding and no changes to Explorer defaults or registry. Its refreshed commands, tabs, active pane/selected item, loading/empty states, readable sizes and LTR paths are reorganized without expanded file permissions.

Use up to 8 tabs per pane, 32 pins, single/dual panes and local name/type/size/date filtering. Cancellable virtualized lists are bounded to 4,000 matches / 30,000 scanned names; no full-device index. Text preview UTF-8 256 KiB, common images 16 MiB, first PDF page 24 MiB; files not executed in preview. Local staged copies no overwrite and directory cap 30,000 entries; same-volume moves/renames only. Cancellation does not undo completed operations. Guarded move/rename undo for unchanged regular files up to 64 MiB with empty original destination. Native Windows Recycle Bin only for regular files on fixed local disks; cancel permanent-delete warnings. Links/cloud placeholders, network locations, cross-drive moves, archives, whole-device search and transfer add-ons are out of scope.

Batch rename selected visible regular local files, preview prefix/suffix/replacement/numbering before explicit apply. Up to 64 files, 64 MiB each, 128 MiB total; collisions/swaps/case-only changes rejected. Guarded session undo refuses changed files or occupied destinations. Keep backups.

![Single-pane File Manager · EN](screens/v1.10.0/Files-single-EN.png)
![Dual-pane File Manager · EN](screens/v1.10.0/Files-dual-EN.png)
![Batch rename preview · EN](screens/v1.10.0/batch-preview-EN.png)

## التحقق / Verification

نجحت اختبارات تشغيل مدير الملفات الفعلي باللغتين على ويندوز المستضاف من نفس بايتات 1.10.0، وشملت عرض جزء/جزأين ولقطات التنقل وعمليات محلية محروسة، ومعاينة إعادة التسمية الجماعية والتطبيق والتراجع ضمن حدود الملفات الاصطناعية. هذه ليست تجربة لكل الملفات أو الأجهزة أو مواقع الشبكة.

The exact 1.10.0 bytes passed the hosted Arabic and English file-manager, real capture and batch-rename fixtures, including guarded local operations on disposable synthetic files. This is not exhaustive testing of arbitrary real files, hardware, or network locations. [Actual runtime evidence](https://github.com/osama2005/Ouzen-Desktop/actions/runs/51584702331).
