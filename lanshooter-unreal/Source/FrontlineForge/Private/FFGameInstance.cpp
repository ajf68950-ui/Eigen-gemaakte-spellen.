#include "FFGameInstance.h"
#include "FFGoals.h"
#include "FFGoalsMode.h"
#include "FFOverdriveMode.h"
#include "Kismet/GameplayStatics.h"
#include "GameFramework/GameUserSettings.h"
#include "Misc/SecureHash.h"
#include "Misc/Guid.h"
#include "Misc/PackageName.h"
#include "Engine/Engine.h"
#include "Engine/World.h"
#include "HAL/IConsoleManager.h"

static const TCHAR* SlotName = TEXT("FFProfile");

struct FFMapEntry { const TCHAR* Path; const TCHAR* Name; };
/** Levels die je kunt kiezen. Een level dat (nog) niet bestaat, wordt overgeslagen. */
static const FFMapEntry MapList[] = {
	{ TEXT("/Game/Maps/Dagbesteding_Licht"), TEXT("Dagbesteding") },
	{ TEXT("/Game/Maps/Testarena"), TEXT("Testarena") },
	{ TEXT("/Game/Maps/Dagbesteding"), TEXT("Dagbesteding (eerste versie)") },
};

static TArray<int32> ExistingMaps()
{
	TArray<int32> Out;
	for (int32 i = 0; i < UE_ARRAY_COUNT(MapList); ++i)
	{
		if (FPackageName::DoesPackageExist(MapList[i].Path)) Out.Add(i);
	}
	if (Out.Num() == 0) Out.Add(UE_ARRAY_COUNT(MapList) - 1);
	return Out;
}

int32 UFFGameInstance::CurrentMapIndex() const
{
	const TArray<int32> Have = ExistingMaps();
	return Save && Have.Contains(Save->MapChoice) ? Save->MapChoice : Have[0];
}

FName UFFGameInstance::CurrentMap() const { return FName(MapList[CurrentMapIndex()].Path); }
FText UFFGameInstance::CurrentMapName() const { return FText::FromString(MapList[CurrentMapIndex()].Name); }

void UFFGameInstance::StepMap(int32 Dir)
{
	const TArray<int32> Have = ExistingMaps();
	const int32 At = Have.IndexOfByKey(CurrentMapIndex());
	Save->MapChoice = Have[(At + Dir + Have.Num()) % Have.Num()];
	SaveProfile();
}

void UFFGameInstance::Init()
{
	Super::Init();
	Save = Cast<UFFSaveGame>(UGameplayStatics::LoadGameFromSlot(SlotName, 0));
	if (!Save)
	{
		Save = Cast<UFFSaveGame>(UGameplayStatics::CreateSaveGameObject(UFFSaveGame::StaticClass()));
		Save->PlayerName = FString::Printf(TEXT("Soldaat%d"), FMath::RandRange(100, 999));
	}
	Save->Look.Sanitize();
}

void UFFGameInstance::OnStart()
{
	Super::OnStart();
	// Niet al in Init: daarna laadt de engine zijn eigen instellingen en stond alles weer op Episch.
	if (!IsDedicatedServerInstance()) ApplyGraphics();
}

void UFFGameInstance::SaveProfile()
{
	if (Save) UGameplayStatics::SaveGameToSlot(Save, SlotName, 0);
}

void UFFGameInstance::ApplyGraphics()
{
	UGameUserSettings* S = GEngine ? GEngine->GetGameUserSettings() : nullptr;
	if (!S || !Save) return;
	// Laag/Midden/Hoog = UE-schaalbaarheid 0/1/2 (Episch = 3 laten we weg).
	S->SetOverallScalabilityLevel(FMath::Clamp(Save->Quality, 0, 2));
	S->SetFullscreenMode(Save->bFullscreen ? EWindowMode::WindowedFullscreen : EWindowMode::Windowed);
	S->SetResolutionScaleNormalized(FMath::Clamp(Save->ResolutionScale, 50.f, 100.f) / 100.f);
	S->SetVSyncEnabled(false);
	S->SetFrameRateLimit(Save->Quality == 0 ? 60.f : 0.f);
	S->ApplySettings(false);
	S->SaveSettings();

	// Extra zuinig op Laag (UHD 630). Zelfde voorrang als de schaalbaarheid, zodat Midden en Hoog het weer terugzetten.
	if (Save->Quality == 0)
	{
		auto Set = [](const TCHAR* Name, float Value)
		{
			if (IConsoleVariable* V = IConsoleManager::Get().FindConsoleVariable(Name)) V->Set(Value, ECVF_SetByScalability);
		};
		Set(TEXT("r.Shadow.MaxResolution"), 512.f);
		Set(TEXT("r.ViewDistanceScale"), 0.6f);
		Set(TEXT("r.SSR.Quality"), 0.f);
		Set(TEXT("r.AmbientOcclusionLevels"), 0.f);
	}
	UE_LOG(LogTemp, Display, TEXT("[FF] Kwaliteit %d toegepast (schaalbaarheid %d, scherpte %.0f%%)"), Save->Quality, S->GetOverallScalabilityLevel(), Save->ResolutionScale);
}

void UFFGameInstance::PlaySolo()
{
	bShowMainMenu = false;
	// Een listen server: je speelt zelf en vrienden kunnen op je IP:8832 meedoen.
	UGameplayStatics::OpenLevel(this, CurrentMap(), true, TEXT("listen"));
}

const FFModeInfo& UFFGameInstance::CurrentMode() const
{
	const TArray<FFModeInfo>& M = FFGoals::Modes();
	return M[Save && M.IsValidIndex(Save->ModeChoice) ? Save->ModeChoice : 0];
}

void UFFGameInstance::StepMode(int32 Dir)
{
	const int32 N = FFGoals::Modes().Num();
	Save->ModeChoice = (FMath::Clamp(Save->ModeChoice, 0, N - 1) + Dir + N) % N;
	SaveProfile();
}

void UFFGameInstance::PlayBots()
{
	bShowMainMenu = false;
	const FName Id = CurrentMode().Id;
	const bool bTeams = FFGoals::IsGoalMode(Id);
	const UClass* Rules = bTeams ? AFFGoalsMode::StaticClass() : AFFOverdriveMode::StaticClass();
	UGameplayStatics::OpenLevel(this, CurrentMap(), true, FString::Printf(TEXT("listen?game=%s?Mode=%s?Bots=%d"), *Rules->GetPathName(), *Id.ToString(), bTeams ? 11 : 7));
}

TSubclassOf<AGameModeBase> UFFGameInstance::OverrideGameModeClass(TSubclassOf<AGameModeBase> GameModeClass, const FString& MapName, const FString& Options, const FString& Portal) const
{
	const bool bAsked = !UGameplayStatics::ParseOption(Options, TEXT("game")).IsEmpty();
	if (!bAsked && IsDedicatedServerInstance())
	{
		const FString Mode = FPlatformMisc::GetEnvironmentVariable(TEXT("LANSHOOTER_MODE")).ToLower();
		if (Mode == TEXT("overdrive")) return AFFOverdriveMode::StaticClass();
		if (FFGoals::IsGoalMode(FName(*Mode))) return AFFGoalsMode::StaticClass();
	}
	return Super::OverrideGameModeClass(GameModeClass, MapName, Options, Portal);
}

void UFFGameInstance::HostGame()
{
	bShowMainMenu = false;
	const FString Opt = FString::Printf(TEXT("listen?Team1=%s?Team2=%s"),
		*Save->HostTeam1.Replace(TEXT(" "), TEXT("_")), *Save->HostTeam2.Replace(TEXT(" "), TEXT("_")));
	UGameplayStatics::OpenLevel(this, CurrentMap(), true, Opt);
}

void UFFGameInstance::JoinServer(const FString& Address)
{
	bShowMainMenu = false;
	FString Addr = Address.TrimStartAndEnd();
	if (Addr.IsEmpty()) Addr = TEXT("127.0.0.1");
	if (!Addr.Contains(TEXT(":"))) Addr += TEXT(":8832");
	Save->LastServer = Address.TrimStartAndEnd();
	SaveProfile();
	if (APlayerController* PC = GetFirstLocalPlayerController())
	{
		PC->ClientTravel(Addr, TRAVEL_Absolute);
	}
}

void UFFGameInstance::ReturnToMainMenu()
{
	bShowMainMenu = true;
	UGameplayStatics::OpenLevel(this, CurrentMap(), true);
}

FString UFFGameInstance::HashPassword(const FString& Salt, const FString& Password)
{
	// SHA-1 met zout. Genoeg om het admin-scherm op een gedeelde pc af te
	// schermen; geen echte beveiliging (bestand staat lokaal).
	const FTCHARToUTF8 Utf8(*(Salt + Password));
	return FSHA1::HashBuffer(Utf8.Get(), Utf8.Length()).ToString();
}

bool UFFGameInstance::HasAdminPassword() const { return Save && !Save->AdminHash.IsEmpty(); }

void UFFGameInstance::SetAdminPassword(const FString& Password)
{
	Save->AdminSalt = FGuid::NewGuid().ToString();
	Save->AdminHash = HashPassword(Save->AdminSalt, Password);
	SaveProfile();
}

bool UFFGameInstance::CheckAdminPassword(const FString& Password) const
{
	return Save && Save->AdminHash == HashPassword(Save->AdminSalt, Password);
}
