# MnknDPI

[English](README.md)

Windows için, sitelerin derin paket incelemesi (DPI) veya DNS ile engellenmesine karşı sade bir program. Tek bir anahtarı var. Sürücü, yönetici izni ve komut satırı gerekmez.

![MnknDPI ana ekranı](docs/images/home-tr.png)

## Neler yapar?

- **Tek anahtarla açılır.** Kapatınca önceki ayarların geri gelir.
- **Yöntemi kendisi bulur.** Bağlantı kesilirse sıradaki yöntemi dener, işe yarayanı o site için hatırlar.
- **DNS sorgularını şifreler** (DNS over HTTPS). Sağlayıcın yanlış adresle yanıt veremez.
- **Hangi sitelerde çalışacağını sen seçersin:** tüm siteler, sadece listendekiler veya listendekiler hariç.
- **Tepside çalışır**, istersen Windows ile başlar. Açık ve koyu tema. Türkçe, İngilizce, Almanca ve Rusça; dil Windows ile aynı seçilir.

## Kurulum

1. Releases sayfasından `MnknDPI-…-win-x64.zip` dosyasını indir ve bir klasöre çıkar.
2. `MnknDPI.exe` dosyasını aç ve anahtarı çevir.

Windows 10 veya 11, 64 bit gerekir.

## Neleri kapsar?

Windows'un vekil sunucu ayarını kullanan programlarda çalışır: Chrome, Edge, Opera ve birçok masaüstü uygulaması. Firefox'ta “Sistem vekil sunucu ayarlarını kullan” seçili olmalı. Bu ayarı kullanmayan programlar, çoğu oyun ve sesli görüşmeler (UDP) kapsam dışındadır. Önceden açık olan bir programı, ayarı fark etmesi için yeniden başlat.

## Bilmen gerekenler

- **VPN değildir.** Trafiğini şifrelemez, IP adresini gizlemez. IP adresi engellenmiş siteleri açamaz.
- **Her filtreye karşı işe yaramaz.** Hangi yöntemin çalışacağı sağlayıcına bağlıdır, bazen hiçbiri çalışmaz.
- **Antivirüsler bölmeyi geri alabilir.** Bazı ürünler istekleri göndermeden önce bilgisayarında birleştirir. MnknDPI bunu fark edip sana söyler; `MnknDPI.exe` için ağ trafiği taramasını kapatmak işe yarayabilir. DNS engelleri bundan etkilenmez.
- **VPN ve vekil programları** aynı Windows ayarını değiştirebilir. Aynı anda birini kullan.
- Yaşadığın yerdeki kurallara uymak senin sorumluluğundadır.

## Nasıl çalışır?

MnknDPI kendi bilgisayarında (`127.0.0.1`) küçük bir vekil sunucu çalıştırır ve bir yapılandırma betiğiyle Windows'u ona yönlendirir. Verilerin başkasının sunucusundan geçmez. Discord güncelleyicisi gibi yalnızca klasik vekil ayarını bilen programlar da ona yönlendirilir. Program zorla kapatılırsa, arka planda bekleyen küçük bir kopyası önceki ayarını geri getirir.

Filtreler genellikle bir bağlantının ilk isteğindeki site adına bakar. MnknDPI yalnızca bu isteğin gönderilme biçimini değiştirir, kalan veriyi dokunmadan aktarır. HTTPS şifrelemesi tarayıcınla site arasında kalır.

| Teknik | Hafif | Dengeli | Kayıt bölme | Güçlü |
| --- | :-: | :-: | :-: | :-: |
| İsteği, site adının ortasından da geçecek şekilde TCP parçalarına bölme | ✓ | ✓ | | ✓ |
| Parçaları ters sırada ulaştırma | | ✓ | | ✓ |
| TLS kaydını bölme | | | ✓ | ✓ |

*Otomatik*, bunları soldan sağa dener.

## Geliştirme

.NET 10 SDK gerekir.

```powershell
dotnet build src/MnknDpi.App
dotnet test tests/MnknDpi.Core.Tests
dotnet run --project src/MnknDpi.App -- --demo
```

`--demo` (yalnızca Debug derlemesinde) arayüzü örnek sitelerle açar, Windows'un vekil ayarını değiştirmez.

- `src/MnknDpi.Core`: vekil sunucu, bölme yöntemleri, şifreli DNS, yöntem arama. Arayüzden bağımsızdır.
- `src/MnknDpi.App`: WPF arayüzü. Dil eklemek için `Strings/en.xaml` dosyasını çevir, `Texts.cs` içine ekle.

Sorun bildirirken sağlayıcını, antivirüsünü, denediğin yöntemi ve DNS seçimini yaz.

## Teşekkürler ve lisans

Bu teknikleri yaygınlaştıran [GoodbyeDPI](https://github.com/ValdikSS/GoodbyeDPI) ve [ByeDPI](https://github.com/hufrea/byedpi) projelerine teşekkürler. MnknDPI onlardan kod içermez. [MIT](LICENSE) lisanslıdır.
