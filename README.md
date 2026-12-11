# Four Shadows

**الظلال الأربعة**

A 2D action-platformer with roguelite elements, starring a squad of four ninjas.

Produced and developed by **Mohammed Ziyad**.

إنتاج وتطوير: **محمد زياد**

## Open the project

1. Install **Unity 6000.3.25f1** (Unity Hub → Installs → Install Editor → Archive).
2. In Unity Hub choose **Add**, then select this folder (the one that contains `Assets`, `Packages` and `ProjectSettings`).
3. Open it. The first import takes a few minutes while Unity rebuilds the `Library` folder.
4. Open `Assets/_Project/Scenes/MainMenu.unity` and press **Play**.

## Build

File → Build Profiles → Windows → Build.

## Protecting the playable build

- **Keep builds out of this repository.** Anything in a public repository can be downloaded by anyone. The `.gitignore` already excludes the `Build/` and `Builds/` folders, so don't move or commit the `.exe` into the project.
- **Publish the build somewhere you control**, such as an itch.io page (free, paid or "name your price") or Steam. Put it in GitHub Releases only if you're happy for it to be a free download.
- **Use IL2CPP for release builds:** Edit → Project Settings → Player → Other Settings → Scripting Backend → **IL2CPP**. The game then ships as native code instead of readable .NET DLLs, so the scripts are much harder to read back. It needs the *Windows Build Support (IL2CPP)* module from Unity Hub and Visual Studio with the *Desktop development with C++* workload.
- **Set Managed Stripping Level to High** in the same panel, so unused code is removed from the build.
- **Keep your name in the game.** The credits and the company name in Player Settings show it is your work.
- **Copyright:** this repository has no open-source licence, so nobody may republish, sell or claim the game without permission. If someone uploads it elsewhere, use that site's copyright (DMCA) takedown form; GitHub, itch.io and Steam all have one. Your project files and commit history are your proof of authorship.
- **No method is 100% secure.** Any game that runs on a player's PC can be copied. These steps make copying harder and make it easy to prove the game is yours.

### حماية النسخة الجاهزة للعب

- **لا ترفع ملفات الـ Build في هذا المستودع:** أي شيء في مستودع عام يقدر أي أحد ينزّله. ملف `.gitignore` يستثني مجلدي `Build/` و`Builds/`، فلا تنقل ملف الـ `.exe` داخل المشروع.
- **انشر اللعبة في مكان تتحكم فيه:** مثل صفحة على itch.io (مجانية أو مدفوعة أو بسعر يختاره اللاعب) أو Steam. ارفعها في GitHub Releases فقط إذا ما عندك مانع تكون مجانية للتحميل.
- **استخدم IL2CPP في نسخة النشر:** Edit ← Project Settings ← Player ← Other Settings ← Scripting Backend ← **IL2CPP**. كذا يتحول الكود إلى كود أصلي (native) بدل ملفات DLL سهلة القراءة، فيصير استرجاع السكربتات أصعب بكثير. يحتاج إضافة *Windows Build Support (IL2CPP)* من Unity Hub، وبرنامج Visual Studio مع حزمة *Desktop development with C++*.
- **خلّ Managed Stripping Level على High** من نفس الصفحة، عشان يُحذف الكود غير المستخدم من النسخة.
- **خلّ اسمك داخل اللعبة:** شاشة الـ Credits واسم الشركة في Player Settings تثبت إن العمل لك.
- **حقوق النشر:** هذا المستودع ما له رخصة مفتوحة المصدر، فما يحق لأحد يعيد نشر اللعبة أو يبيعها أو ينسبها لنفسه بدون إذن. إذا أحد رفعها في مكان ثاني، استخدم نموذج بلاغ حقوق النشر (DMCA) في نفس الموقع؛ GitHub وitch.io وSteam كلها فيها هالنموذج. ملفات المشروع وسجل الـ commits هي إثباتك إنك صاحب العمل.
- **ما فيه حماية 100%:** أي لعبة تشتغل على جهاز اللاعب ممكن تنسخ. هذي الخطوات تصعّب النسخ وتسهّل عليك تثبت إن اللعبة لك.

---

© Mohammed Ziyad. All rights reserved.
