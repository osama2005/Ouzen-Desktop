# Optional local dock download progress provider / مزود تقدّم التنزيل المحلي

Ouzen does not read another application's files, process memory, browser history or undocumented taskbar state. Windows' public taskbar progress API supplies setters, not a cross-app progress getter. The optional **Show reported download progress** dock setting only reads explicitly published data in the Ouzen-owned directory. Existing browsers/downloaders do not automatically support this contract.

A cooperating, same-user local application may atomically publish `%LOCALAPPDATA%\OuzenDesktop\dock-progress\<PID>.json`. Create the ordinary local directory if necessary. File size <=4096 bytes; UTF-8 JSON; do not use links, remote locations, or reparse points. The app's observed actual running top-level window must be matched to a dock slot. Its publisher must update at least every 15 seconds, and remove its own publication when the download finishes. Example schema (illustrative PID/time only):

```json
{"operation":"download","pid":1234,"processStart":134100000000000000,"percent":37,"state":"normal"}
```

- `pid`: current process ID; positive unsigned integer.
- `processStart`: exact Windows process creation FILETIME (`GetProcessTimes` creation ticks, or .NET `Process.StartTime.ToFileTimeUtc()`), positive unsigned integer; prevents stale PID reuse.
- `percent`: integer 0–100, measured by the publishing downloader; not estimated by Ouzen.
- `state`: `normal`, `paused`, `error`. Copy jobs and unrelated operations are not labelled downloads.
- The exact verified observed process and source window identity must still match; stale (>15 seconds), future, invalid, overly large or missing data is ignored. Only the existing user's local cooperating applications can publish; this is not a cross-user or authenticity/security protocol. No secrets or URLs are needed or accepted. The dock does not modify publishers' files.

بالعربي: لا يمكن لأوزن معرفة تقدّم تنزيل أي تطبيق عشوائيًا. يجب أن يرسل التطبيق نفسه النسبة الحقيقية وفق هذا العقد المحلي، وبعد تفعيل الخيار يظهر شريط التقدّم على أيقونة التطبيق المطابقة. عند غياب البيانات أو انتهاء صلاحيتها لا يظهر رقم وهمي. الملفات الاختبارية في الاختبارات تحاكي مزودًا متوافقًا فقط، وليست تنزيلات فعلية من المتصفح. معاينات النوافذ المحمية أو المرتفعة الصلاحيات مستثناة، والمعاينة الحية المصغرة اختيارية وتتحقق من هوية النافذة وحالة حماية العرض قبل الإظهار وأثناءه.
