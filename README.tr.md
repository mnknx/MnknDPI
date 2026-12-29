# MnknDPI

[English](README.md)

Windows ve Linux için, sitelerin derin paket incelemesi (DPI) veya DNS ile engellenmesine karşı sade bir program. Tek bir anahtarı var. Sürücü, yönetici izni ve komut satırı gerekmez.

![MnknDPI ana ekranı](docs/images/home-tr.png)

## Neler yapar?

- **Tek anahtarla açılır.** Kapatınca önceki ayarların geri gelir.
- **Yöntemi kendisi bulur.** Bağlantı kesilirse sıradaki yöntemi dener, işe yarayanı o site için hatırlar.
- **DNS sorgularını şifreler** (DNS over HTTPS). Sağlayıcın yanlış adresle yanıt veremez.
- **Hangi sitelerde çalışacağını sen seçersin:** tüm siteler, sadece listendekiler veya listendekiler hariç.
- **Programları kendi üzerinden açar.** Bazı programlar sistemin vekil ayarına uymaz. Onları Programlar sayfasından aç.
- **Tepside çalışır**, istersen bilgisayarla birlikte başlar. Açık ve koyu tema. Türkçe, İngilizce, Almanca ve Rusça; dil, sisteminle aynı seçilir.

## Kurulum

[Releases sayfasından](https://github.com/mnknx/MnknDPI/releases) indir.

**Windows** (Windows 10 veya 11, 64 bit)

1. `MnknDPI-…-win-x64.zip` dosyasını bir klasöre çıkar.
2. `MnknDPI.exe` dosyasını aç ve anahtarı çevir.

**Ubuntu, Debian, Mint** (64 bit)

1. Paketi kur: `sudo apt install ./mnkndpi_…_amd64.deb`
2. MnknDPI'ı uygulama menüsünden aç ve anahtarı çevir.

**Diğer Linux dağıtımları** (64 bit)

1. `MnknDPI-…-linux-x64.tar.gz` dosyasını çıkar.
2. Klasörde `./install.sh` komutunu çalıştır. Yalnızca senin kullanıcın için kurar; `./install.sh --remove` geri alır.

## Neleri kapsar?

Sistemin vekil sunucu ayarını kullanan programlarda çalışır: Chrome, Edge, Opera ve birçok masaüstü uygulaması. Firefox'ta “Sistem vekil sunucu ayarlarını kullan” seçili olmalı. Önceden açık olan bir programı, ayarı fark etmesi için yeniden başlat.

Bazı programlar bu ayara uymaz. Onları **Programlar** sayfasında listene ekle ve oradan aç. MnknDPI, vekil adresini `HTTPS_PROXY` ve `HTTP_PROXY` değişkenleriyle yalnızca o programa bildirir. Birçok program bunlara uyar, ama hepsi değil. Program açıksa önce, saatin yanındaki simgesi dahil, tamamen kapat.

Sesli görüşmeler ve oyun sunucularıyla bağlantı genellikle UDP kullanır; MnknDPI UDP'ye karışmaz.

Linux'ta ayar GNOME, Cinnamon, Unity, Budgie, Pantheon, Deepin ve KDE Plasma'da değiştirilir. Firefox, GNOME ayarları yüklüyse diğer masaüstlerinde de bu ayara uyar. Chrome ve benzerleri ise Xfce veya LXQt gibi masaüstlerinde uymaz. Orada MnknDPI ana sayfada ne yapacağını gösterir:

1. Tarayıcını tamamen kapat.
2. MnknDPI'da adının yanındaki **Aç**'a bas.
3. Girdiğin siteler artık Etkinlik sayfasında görünür.

Elle yapmak istersen tarayıcıyı Ayarlar sayfasındaki adresle başlat:

```sh
google-chrome --proxy-pac-url=http://127.0.0.1:8881/mnkn.pac
```

Masaüstü olmayan bilgisayarda MnknDPI terminalde çalışır. Seçenekleri `mnkndpi --help` listeler.

```sh
mnkndpi --console --method records
```

## Bilmen gerekenler

- **VPN değildir.** Trafiğini şifrelemez, IP adresini gizlemez. IP adresi engellenmiş siteleri açamaz.
- **Her filtreye karşı işe yaramaz.** Hangi yöntemin çalışacağı sağlayıcına bağlıdır, bazen hiçbiri çalışmaz.
- **Antivirüsler bölmeyi geri alabilir.** Bazı ürünler istekleri göndermeden önce bilgisayarında birleştirir. MnknDPI bunu fark edip sana söyler; `MnknDPI.exe` için ağ trafiği taramasını kapatmak işe yarayabilir. DNS engelleri bundan etkilenmez.
- **VPN ve vekil programları** aynı ayarı değiştirebilir. Aynı anda birini kullan.
- Yaşadığın yerdeki kurallara uymak senin sorumluluğundadır.

## Nasıl çalışır?

MnknDPI kendi bilgisayarında (`127.0.0.1`) küçük bir vekil sunucu çalıştırır ve bir yapılandırma betiğiyle sistemi ona yönlendirir. Verilerin başkasının sunucusundan geçmez. Discord güncelleyicisi gibi yalnızca klasik vekil ayarını bilen programlar da ona yönlendirilir. Program Windows'ta zorla kapatılırsa, arka planda bekleyen küçük bir kopyası önceki ayarını geri getirir. Linux'ta programlar o zaman doğrudan bağlanır, ayar da sonraki açılışta geri gelir.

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
dotnet run --project src/MnknDpi.App -- --demo     # Windows
dotnet run --project src/MnknDpi.Linux -- --demo   # Linux
```

`--demo` (yalnızca Debug derlemesinde) arayüzü örnek sitelerle açar, vekil ayarını değiştirmez. Linux arayüzü bu şekilde Windows'ta da çalışır.

- `src/MnknDpi.Core`: vekil sunucu, bölme yöntemleri, şifreli DNS, yöntem arama. Arayüzden bağımsızdır.
- `src/MnknDpi.App`: Windows arayüzü (WPF).
- `src/MnknDpi.Linux`: Linux arayüzü (Avalonia) ve terminal modu.
- `src/Shared`: ikisinin ortak ekran mantığı, ayarları ve çevirileri. Dil eklemek için `Shared/Strings/en.xaml` ve `MnknDpi.Linux/Strings/en.xaml` dosyalarını çevir, `Texts.cs` içine ekle.
- `packaging/linux`: Linux paketlerini oluşturur ve dener.

Sorun bildirirken sistemini, sağlayıcını, antivirüsünü, denediğin yöntemi ve DNS seçimini yaz.

## Teşekkürler ve lisans

Bu teknikleri yaygınlaştıran [GoodbyeDPI](https://github.com/ValdikSS/GoodbyeDPI) ve [ByeDPI](https://github.com/hufrea/byedpi) projelerine teşekkürler. MnknDPI onlardan kod içermez. Linux arayüzü [Avalonia](https://avaloniaui.net) kullanır. [MIT](LICENSE) lisanslıdır.
