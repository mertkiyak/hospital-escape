/// <summary>
/// Ses bankasındaki (<see cref="SoundBank"/>) ortak seslerin adları. Kod bu sabitleri kullanır; bankada aynı adlı kayda
/// klip sürüklenince oyunun her yerinde o ses çalar. Yeni ad eklenirse <see cref="All"/>'a da eklenmeli ki
/// "Ses Bankasını Kur" menüsü bankaya kaydını açsın.
/// </summary>
public static class SoundIds
{
    // Envanter / inceleme
    public const string Pickup = "esya_al";
    public const string ItemArrive = "esya_yuvaya";
    public const string SlotSelect = "yuva_sec";
    public const string DropCancel = "birak_iptal";
    public const string InspectOpen = "incele_ac";
    public const string InspectClose = "incele_kapa";

    // Kamera / geçiş
    public const string CameraMove = "kamera_don";
    public const string SceneTransition = "gecis";

    // Kapı, dolap, kapak, çekmece
    public const string DoorOpen = "kapi_ac";
    public const string DoorClose = "kapi_kapa";
    public const string DoorLocked = "kapi_kilitli";
    public const string CabinetOpen = "dolap_ac";
    public const string CabinetClose = "dolap_kapa";
    public const string CabinetLocked = "dolap_kilitli";
    public const string LidOpen = "kapak_ac";
    public const string LidClose = "kapak_kapa";
    public const string DrawerOpen = "cekmece_ac";
    public const string DrawerClose = "cekmece_kapa";
    public const string DrawerLocked = "cekmece_kilitli";

    // Elektronik (keypad, okuyucular)
    public const string Beep = "bip";
    public const string Accept = "kabul";
    public const string Denied = "red";

    // Anahtar, kilit, kasa
    public const string KeyInsert = "anahtar_sok";
    public const string KeyTurn = "anahtar_cevir";
    public const string PadlockOpen = "asma_kilit_ac";
    public const string WheelTick = "cark_tik";
    public const string SafeOpen = "kasa_ac";

    // Okuyucu, elektrik, bilgisayar
    public const string CardSwipe = "kart_okut";
    public const string Switch = "salter";
    public const string Spark = "kivilcim";
    public const string PowerOn = "guc_gelis";
    public const string BatteryInsert = "pil_tak";
    public const string BatteryClick = "pil_klik";
    public const string PcBoot = "pc_acilis";
    public const string PcHum = "pc_dongu";
    public const string CrtOn = "crt_acilis";

    // Jeneratör, soğutma
    public const string GeneratorCrank = "jenerator_mars";
    public const string GeneratorStart = "jenerator_calis";
    public const string GeneratorRun = "jenerator_dongu";
    public const string GeneratorCough = "jenerator_oksur";
    public const string FanTwitch = "fan_kisa";
    public const string FanSpinUp = "fan_hizlan";
    public const string FuelPour = "yakit_dok";
    public const string ValveTurn = "vana_cevir";
    public const string WaterFlow = "su_akis";

    // Eczane, diğer mekanizmalar
    public const string BottlePour = "sise_dok";
    public const string Stir = "karistir";
    public const string HeaterRun = "isitma_calis";
    public const string HeaterDone = "isitma_bitti";
    public const string Unscrew = "vida_sok";
    public const string CoverDrop = "kapak_dus";
    public const string CurtainOpen = "perde_ac";
    public const string CurtainClose = "perde_kapa";
    public const string Mop = "paspas";
    public const string VinylCrackle = "plak_cizirti";
    public const string Paper = "kagit";
    public const string ElevatorDoor = "asansor_kapi";

    /// <summary>Koleksiyon oyuncağının kendi sesi: "oyuncak_" + oyuncak id'si (bankada varsa çalar).</summary>
    public const string ToyPrefix = "oyuncak_";
    public const string ToyDuck = ToyPrefix + "ordek";

    // Ödül
    public const string Solved = "bulmaca_cozuldu";
    public const string Collect = "koleksiyon";
    public const string Achievement = "basarim";

    // Arayüz
    public const string UiClick = "ui_tik";
    public const string UiHover = "ui_uzerine";
    public const string MenuOpen = "menu_ac";
    public const string MenuClose = "menu_kapa";

    public static readonly string[] All =
    {
        Pickup, ItemArrive, SlotSelect, DropCancel, InspectOpen, InspectClose,
        CameraMove, SceneTransition,
        DoorOpen, DoorClose, DoorLocked, CabinetOpen, CabinetClose, CabinetLocked, LidOpen, LidClose,
        DrawerOpen, DrawerClose, DrawerLocked,
        Beep, Accept, Denied,
        KeyInsert, KeyTurn, PadlockOpen, WheelTick, SafeOpen,
        CardSwipe, Switch, Spark, PowerOn, BatteryInsert, BatteryClick, PcBoot, PcHum, CrtOn,
        GeneratorCrank, GeneratorStart, GeneratorRun, GeneratorCough, FanTwitch, FanSpinUp, FuelPour, ValveTurn, WaterFlow,
        BottlePour, Stir, HeaterRun, HeaterDone, Unscrew, CoverDrop, CurtainOpen, CurtainClose, Mop, VinylCrackle, Paper, ElevatorDoor, ToyDuck,
        Solved, Collect, Achievement,
        UiClick, UiHover, MenuOpen, MenuClose,
    };

    /// <summary>Bu adın varsayılan kategorisi (bankada kayıt ilk açılırken kullanılır).</summary>
    public static SoundCategory DefaultCategory(string id)
    {
        switch (id)
        {
            case Pickup: case ItemArrive: case SlotSelect: case DropCancel:
            case InspectOpen: case InspectClose: case CameraMove: case SceneTransition:
            case Collect: case Achievement:
            case UiClick: case UiHover: case MenuOpen: case MenuClose:
                return SoundCategory.Arayuz;
            default:
                return SoundCategory.Efekt;
        }
    }
}
