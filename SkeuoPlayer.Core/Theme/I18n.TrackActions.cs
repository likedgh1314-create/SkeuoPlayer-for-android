using SkeuoPlayer.Core.Model;
using System;
using System.Collections.Generic;
namespace SkeuoPlayer.Core.Theme;
public static partial class I18n
{
    private const int TaKeyCount = 15;
    private static readonly Dictionary<string, string[]> TaPacks = BuildTaPacks();
    private static Dictionary<string, string[]> BuildTaPacks()
    {
        var packs = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        void Add(string code, string[] values)
        {
            if (values == null || values.Length != TaKeyCount) return;
            packs[code] = values;
        }
        Add("zh-TW", new[]
        {
            "分享原始檔案",
            "刪除歌曲",
            "將從裝置中永久刪除該檔案：\n{0}\n此操作無法復原。",
            "為避免誤刪，請輸入驗證碼 {1} 以刪除：\n{0}",
            "4 位數字",
            "驗證碼不正確，未刪除",
            "已刪除",
            "刪除失敗",
            "分享失敗",
            "刪除需驗證碼",
            "刪除歌曲前需輸入隨機 4 位數字，避免誤刪",
            "已加入播放清單",
            "此歌曲已在該播放清單中",
            "該檔案位於 SD 卡或受保護儲存空間，刪除需要一次資料夾授權。請在下一步選擇該檔案所在的資料夾（或 SD 卡根目錄）。",
            "選擇資料夾"
        });
        Add("de", new[]
        {
            "Quelldatei teilen",
            "Titel löschen",
            "Die Datei wird dauerhaft vom Gerät gelöscht:\n{0}\nDas lässt sich nicht rückgängig machen.",
            "Zum Schutz vor Versehen gib den Code {1} ein, um zu löschen:\n{0}",
            "4-stelliger Code",
            "Falscher Code – nichts gelöscht",
            "Gelöscht",
            "Löschen fehlgeschlagen",
            "Teilen fehlgeschlagen",
            "Löschen mit Code",
            "Vor dem Löschen eines Titels wird ein zufälliger 4-stelliger Code verlangt, um Versehen zu vermeiden",
            "Zur Playlist hinzugefügt",
            "Dieser Titel ist bereits in dieser Playlist",
            "Die Datei liegt auf einer SD-Karte oder in geschütztem Speicher. Zum Löschen ist einmalig eine Ordnerfreigabe nötig. Wähle im nächsten Schritt den Ordner, der die Datei enthält (oder das Stammverzeichnis der SD-Karte).",
            "Ordner wählen"
        });
        Add("fr", new[]
        {
            "Partager le fichier source",
            "Supprimer le morceau",
            "Le fichier sera supprimé définitivement de l'appareil :\n{0}\nCette action est irréversible.",
            "Pour éviter toute suppression accidentelle, saisissez le code {1} :\n{0}",
            "Code à 4 chiffres",
            "Code incorrect — rien n'a été supprimé",
            "Supprimé",
            "Échec de la suppression",
            "Échec du partage",
            "Code avant suppression",
            "Un code aléatoire à 4 chiffres est demandé avant de supprimer un morceau, pour éviter toute perte accidentelle",
            "Ajouté à la playlist",
            "Ce morceau est déjà dans cette playlist",
            "Le fichier se trouve sur une carte SD ou dans un stockage protégé. La suppression demande une autorisation de dossier. À l'étape suivante, choisis le dossier qui le contient (ou la racine de la carte SD).",
            "Choisir un dossier"
        });
        Add("es", new[]
        {
            "Compartir archivo original",
            "Eliminar canción",
            "El archivo se eliminará permanentemente del dispositivo:\n{0}\nEsta acción no se puede deshacer.",
            "Para evitar borrados accidentales, escribe el código {1} para eliminar:\n{0}",
            "Código de 4 dígitos",
            "Código incorrecto: no se eliminó nada",
            "Eliminado",
            "Error al eliminar",
            "Error al compartir",
            "Código antes de eliminar",
            "Antes de eliminar una canción se pide un código aleatorio de 4 dígitos para evitar borrados accidentales",
            "Añadido a la lista",
            "Esta canción ya está en esta lista",
            "El archivo está en una tarjeta SD o en almacenamiento protegido. Para eliminarlo hay que autorizar una carpeta. En el paso siguiente elige la carpeta que lo contiene (o la raíz de la tarjeta SD).",
            "Elegir carpeta"
        });
        Add("it", new[]
        {
            "Condividi file originale",
            "Elimina brano",
            "Il file verrà eliminato definitivamente dal dispositivo:\n{0}\nL'operazione non è reversibile.",
            "Per evitare eliminazioni accidentali, inserisci il codice {1} per eliminare:\n{0}",
            "Codice di 4 cifre",
            "Codice errato: nulla è stato eliminato",
            "Eliminato",
            "Eliminazione non riuscita",
            "Condivisione non riuscita",
            "Codice prima di eliminare",
            "Prima di eliminare un brano viene richiesto un codice casuale di 4 cifre per evitare perdite accidentali",
            "Aggiunto alla playlist",
            "Questo brano è già in questa playlist",
            "Il file si trova su una scheda SD o su archiviazione protetta. Per eliminarlo serve un'autorizzazione alla cartella. Nel passaggio successivo scegli la cartella che lo contiene (o la radice della scheda SD).",
            "Scegli cartella"
        });
        Add("pt", new[]
        {
            "Partilhar ficheiro original",
            "Eliminar música",
            "O ficheiro será eliminado permanentemente do dispositivo:\n{0}\nEsta ação não pode ser anulada.",
            "Para evitar eliminações acidentais, introduza o código {1} para eliminar:\n{0}",
            "Código de 4 dígitos",
            "Código incorreto — nada foi eliminado",
            "Eliminado",
            "Falha ao eliminar",
            "Falha ao partilhar",
            "Código antes de eliminar",
            "Antes de eliminar uma música é pedido um código aleatório de 4 dígitos, para evitar perdas acidentais",
            "Adicionado à playlist",
            "Esta música já está nesta playlist",
            "O ficheiro está num cartão SD ou em armazenamento protegido. Para eliminar é preciso autorizar uma pasta. No passo seguinte escolhe a pasta que o contém (ou a raiz do cartão SD).",
            "Escolher pasta"
        });
        Add("ru", new[]
        {
            "Поделиться исходным файлом",
            "Удалить трек",
            "Файл будет безвозвратно удалён с устройства:\n{0}\nОтменить это нельзя.",
            "Чтобы избежать случайного удаления, введите код {1}:\n{0}",
            "Код из 4 цифр",
            "Неверный код — ничего не удалено",
            "Удалено",
            "Не удалось удалить",
            "Не удалось поделиться",
            "Код перед удалением",
            "Перед удалением трека требуется случайный 4-значный код, чтобы избежать случайной потери",
            "Добавлено в плейлист",
            "Этот трек уже есть в этом плейлисте",
            "Файл находится на SD-карте или в защищённом хранилище. Для удаления нужно один раз разрешить доступ к папке. На следующем шаге выберите папку с файлом (или корень SD-карты).",
            "Выбрать папку"
        });
        Add("ko", new[]
        {
            "원본 파일 공유",
            "곡 삭제",
            "기기에서 파일을 영구히 삭제합니다:\n{0}\n이 작업은 되돌릴 수 없습니다.",
            "실수로 삭제하는 것을 막기 위해 인증 코드 {1}을(를) 입력하세요:\n{0}",
            "4자리 숫자",
            "코드가 올바르지 않아 삭제하지 않았습니다",
            "삭제됨",
            "삭제 실패",
            "공유 실패",
            "삭제 시 코드 필요",
            "곡을 삭제하기 전에 무작위 4자리 숫자를 입력하게 하여 실수로 지우는 것을 막습니다",
            "재생목록에 추가됨",
            "이 곡은 이미 이 재생목록에 있습니다",
            "파일이 SD 카드나 보호된 저장소에 있습니다. 삭제하려면 폴더 접근을 한 번 허용해야 합니다. 다음 단계에서 파일이 있는 폴더(또는 SD 카드 루트)를 선택하세요.",
            "폴더 선택"
        });
        Add("nl", new[]
        {
            "Bronbestand delen",
            "Nummer verwijderen",
            "Het bestand wordt permanent van het apparaat verwijderd:\n{0}\nDit kan niet ongedaan worden gemaakt.",
            "Voer om vergissen te voorkomen de code {1} in om te verwijderen:\n{0}",
            "4-cijferige code",
            "Onjuiste code — niets verwijderd",
            "Verwijderd",
            "Verwijderen mislukt",
            "Delen mislukt",
            "Code voor verwijderen",
            "Voor het verwijderen van een nummer is een willekeurige 4-cijferige code nodig om vergissen te voorkomen",
            "Toegevoegd aan afspeellijst",
            "Dit nummer staat al in deze afspeellijst",
            "Het bestand staat op een SD-kaart of in beveiligde opslag. Voor verwijderen is eenmalig mapstoegang nodig. Kies in de volgende stap de map met het bestand (of de hoofdmap van de SD-kaart).",
            "Map kiezen"
        });
        Add("pl", new[]
        {
            "Udostępnij plik źródłowy",
            "Usuń utwór",
            "Plik zostanie trwale usunięty z urządzenia:\n{0}\nTej operacji nie można cofnąć.",
            "Aby uniknąć przypadkowego usunięcia, wpisz kod {1}:\n{0}",
            "Kod 4-cyfrowy",
            "Nieprawidłowy kod — nic nie usunięto",
            "Usunięto",
            "Usuwanie nie powiodło się",
            "Udostępnianie nie powiodło się",
            "Kod przed usunięciem",
            "Przed usunięciem utworu wymagany jest losowy 4-cyfrowy kod, aby uniknąć przypadkowej utraty",
            "Dodano do playlisty",
            "Ten utwór jest już na tej playliście",
            "Plik znajduje się na karcie SD lub w chronionym magazynie. Aby go usunąć, trzeba jednorazowo zezwolić na dostęp do folderu. W następnym kroku wybierz folder z plikiem (lub katalog główny karty SD).",
            "Wybierz folder"
        });
        Add("tr", new[]
        {
            "Kaynak dosyayı paylaş",
            "Şarkıyı sil",
            "Dosya cihazdan kalıcı olarak silinecek:\n{0}\nBu işlem geri alınamaz.",
            "Yanlışlıkla silmeyi önlemek için {1} kodunu girin:\n{0}",
            "4 haneli kod",
            "Kod yanlış — hiçbir şey silinmedi",
            "Silindi",
            "Silinemedi",
            "Paylaşılamadı",
            "Silmeden önce kod",
            "Yanlışlıkla silmeyi önlemek için şarkı silinmeden önce rastgele 4 haneli kod istenir",
            "Çalma listesine eklendi",
            "Bu şarkı zaten bu listede",
            "Dosya bir SD kartta veya korumalı depolamada. Silmek için bir kez klasör izni gerekir. Sonraki adımda dosyanın bulunduğu klasörü (veya SD kart kökünü) seçin.",
            "Klasör seç"
        });
        Add("vi", new[]
        {
            "Chia sẻ tệp gốc",
            "Xóa bài hát",
            "Tệp sẽ bị xóa vĩnh viễn khỏi thiết bị:\n{0}\nKhông thể hoàn tác.",
            "Để tránh xóa nhầm, hãy nhập mã {1} để xóa:\n{0}",
            "Mã 4 chữ số",
            "Mã không đúng — chưa xóa gì",
            "Đã xóa",
            "Xóa thất bại",
            "Chia sẻ thất bại",
            "Cần mã khi xóa",
            "Trước khi xóa bài hát cần nhập mã 4 chữ số ngẫu nhiên để tránh xóa nhầm",
            "Đã thêm vào danh sách phát",
            "Bài hát này đã có trong danh sách này",
            "Tệp nằm trên thẻ SD hoặc bộ nhớ được bảo vệ. Để xóa cần cấp quyền thư mục một lần. Ở bước tiếp theo, hãy chọn thư mục chứa tệp (hoặc thư mục gốc của thẻ SD).",
            "Chọn thư mục"
        });
        Add("ms", new[]
        {
            "Kongsi fail sumber",
            "Padam lagu",
            "Fail akan dipadam secara kekal daripada peranti:\n{0}\nTindakan ini tidak boleh dibatalkan.",
            "Untuk mengelak pemadaman tidak sengaja, masukkan kod {1} untuk memadam:\n{0}",
            "Kod 4 digit",
            "Kod salah — tiada apa dipadam",
            "Dipadam",
            "Gagal memadam",
            "Gagal berkongsi",
            "Kod sebelum padam",
            "Sebelum memadam lagu, kod rawak 4 digit diperlukan untuk mengelak kehilangan tidak sengaja",
            "Ditambah ke senarai main",
            "Lagu ini sudah ada dalam senarai ini",
            "Fail berada pada kad SD atau storan dilindungi. Untuk memadam, kebenaran folder diperlukan sekali. Pada langkah seterusnya, pilih folder yang mengandungi fail (atau akar kad SD).",
            "Pilih folder"
        });
        return packs;
    }
    private static string Ta(int index, string zh, string en, string ja)
    {
        if (!string.IsNullOrEmpty(CurrentCode) && TaPacks.TryGetValue(CurrentCode, out var values))
        {
            if (values != null && index >= 0 && index < values.Length)
            {
                string v = values[index];
                if (!string.IsNullOrEmpty(v)) return v;
            }
        }
        switch (Current)
        {
            case AppLanguage.EnUs: return en;
            case AppLanguage.JaJp: return ja;
            default: return zh;
        }
    }
    public static string ShareSourceFile()
    {
        { var __p = LangPack.T(CurrentCode, "ShareSourceFile"); if (__p != null) return __p; }
        return Ta(0, "分享源文件", "Share the source file", "元ファイルを共有");
    }
    public static string DeleteTrack()
    {
        { var __p = LangPack.T(CurrentCode, "DeleteTrack"); if (__p != null) return __p; }
        return Ta(1, "删除歌曲", "Delete song", "曲を削除");
    }
    public static string DeleteTrackConfirm(string name)
    {
        { var __p = LangPack.T(CurrentCode, "DeleteTrackConfirm"); if (__p != null) return string.Format(__p, name); }
        return string.Format(Ta(2,
            "将从设备中永久删除该文件：\n{0}\n此操作无法撤销。",
            "This permanently deletes the file from your device:\n{0}\nThis cannot be undone.",
            "端末からファイルを完全に削除します：\n{0}\nこの操作は元に戻せません。"), name);
    }
    public static string DeleteTrackCodeMessage(string name, string code)
    {
        { var __p = LangPack.T(CurrentCode, "DeleteTrackCodeMessage"); if (__p != null) return string.Format(__p, name, code); }
        return string.Format(Ta(3,
            "为防止误删，请输入验证码 {1} 以删除：\n{0}",
            "To prevent accidental deletion, type the code {1} to delete:\n{0}",
            "誤削除を防ぐため、確認コード {1} を入力してください：\n{0}"), name, code);
    }
    public static string DeleteCodeHint()
    {
        { var __p = LangPack.T(CurrentCode, "DeleteCodeHint"); if (__p != null) return __p; }
        return Ta(4, "输入 4 位数字", "4-digit code", "4桁の数字");
    }
    public static string DeleteCodeBad()
    {
        { var __p = LangPack.T(CurrentCode, "DeleteCodeBad"); if (__p != null) return __p; }
        return Ta(5, "验证码不正确，未删除", "Wrong code — nothing was deleted", "コードが違います。削除していません");
    }
    public static string DeleteDone()
    {
        { var __p = LangPack.T(CurrentCode, "DeleteDone"); if (__p != null) return __p; }
        return Ta(6, "已删除", "Deleted", "削除しました");
    }
    public static string DeleteFailed()
    {
        { var __p = LangPack.T(CurrentCode, "DeleteFailed"); if (__p != null) return __p; }
        return Ta(7, "删除失败", "Delete failed", "削除に失敗しました");
    }
    public static string ShareFailed()
    {
        { var __p = LangPack.T(CurrentCode, "ShareFailed"); if (__p != null) return __p; }
        return Ta(8, "分享失败", "Sharing failed", "共有に失敗しました");
    }
    public static string DeleteGuardRow()
    {
        { var __p = LangPack.T(CurrentCode, "DeleteGuardRow"); if (__p != null) return __p; }
        return Ta(9, "删除需验证码", "Confirm code before deleting", "削除にコードが必要");
    }
    public static string DeleteGuardSub()
    {
        { var __p = LangPack.T(CurrentCode, "DeleteGuardSub"); if (__p != null) return __p; }
        return Ta(10,
            "删除歌曲前需输入随机生成的 4 位数字，避免误删",
            "A random 4-digit code must be typed before a song is deleted, to avoid accidental loss",
            "誤削除を防ぐため、削除前にランダムな4桁の数字の入力を求めます");
    }
    public static string AddedToPlaylist()
    {
        { var __p = LangPack.T(CurrentCode, "AddedToPlaylist"); if (__p != null) return __p; }
        return Ta(11, "已添加到歌单", "Added to playlist", "プレイリストに追加しました");
    }
    public static string AlreadyInPlaylist()
    {
        { var __p = LangPack.T(CurrentCode, "AlreadyInPlaylist"); if (__p != null) return __p; }
        return Ta(12, "该歌曲已在此歌单中", "This song is already in that playlist", "この曲はすでにこのプレイリストにあります");
    }
    public static string DeleteNeedFolderAccess()
    {
        { var __p = LangPack.T(CurrentCode, "DeleteNeedFolderAccess"); if (__p != null) return __p; }
        return Ta(13,
            "该文件位于 SD 卡或受保护存储中，删除需要一次文件夹授权。请在下一步选择该文件所在的文件夹（或 SD 卡根目录）。",
            "This file is on an SD card or protected storage. Deleting it needs a one-time folder permission. In the next step pick the folder that holds it (or the SD card root).",
            "このファイルはSDカードまたは保護された保存領域にあります。削除にはフォルダの許可が1回必要です。次の画面でこのファイルが入っているフォルダ（またはSDカードのルート）を選んでください。");
    }
    public static string DeleteGrantFolder()
    {
        { var __p = LangPack.T(CurrentCode, "DeleteGrantFolder"); if (__p != null) return __p; }
        return Ta(14, "选择文件夹", "Choose folder", "フォルダを選択");
    }
}
