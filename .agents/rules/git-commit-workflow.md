---
description: Local-only auto-commit workflow; never push without explicit user approval.
trigger: always_on
---

# Git Commit & Push Workflow

- **Her Değişiklikten Sonra Yerel Commit Oluştur**: Projede bir görev/değişiklik tamamlanıp derleme/doğrulama geçtikten sonra otomatik olarak yerel bir `git commit` oluştur.
- **Sadece İlgili Dosyaları Ekle**: Commit'e yalnızca o görev kapsamında bilinçli olarak değiştirilen/eklenen dosyaları (ve ilgili `.meta` dosyalarını) dahil et; `.cache/`, `.vscode/` veya Unity'nin otomatik değiştirdiği ilgisiz dosyaları ekleme.
- **Onay Olmadan Push Etme**: Kullanıcı açıkça istemedikçe kesinlikle `git push` çalıştırma ve PR açma/güncelleme.
