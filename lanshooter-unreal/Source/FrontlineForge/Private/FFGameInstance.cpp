#include "FFGameInstance.h"
#include "FFOverdriveMode.h"
#include "Kismet/GameplayStatics.h"
#include "GameFramework/GameUserSettings.h"
#include "Misc/SecureHash.h"
#include "Misc/Guid.h"
#include "Engine/Engine.h"
#include "Engine/World.h"

static const TCHAR* SlotName = TEXT("FFProfile");
static const FName MapPath("/Game/Maps/Dagbesteding");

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

	// Extra zuinig op Laag (UHD 630): geen schaduwen van lampen, korter zicht.
	if (GEngine)
	{
		auto Exec = [](const TCHAR* Cmd) { if (GEngine && GEngine->GameViewport) GEngine->Exec(GEngine->GameViewport->GetWorld(), Cmd); };
		if (Save->Quality == 0)
		{
			Exec(TEXT("r.Shadow.MaxResolution 512"));
			Exec(TEXT("r.ViewDistanceScale 0.6"));
			Exec(TEXT("r.SSR.Quality 0"));
			Exec(TEXT("r.AmbientOcclusionLevels 0"));
		}
	}
}

void UFFGameInstance::PlaySolo()
{
	bShowMainMenu = false;
	// Een listen server: je speelt zelf en vrienden kunnen op je IP:8832 meedoen.
	UGameplayStatics::OpenLevel(this, MapPath, true, TEXT("listen"));
}

void UFFGameInstance::PlayOverdrive(int32 Bots)
{
	bShowMainMenu = false;
	UGameplayStatics::OpenLevel(this, MapPath, true, FString::Printf(TEXT("listen?game=%s?Bots=%d"), *AFFOverdriveMode::StaticClass()->GetPathName(), Bots));
}

TSubclassOf<AGameModeBase> UFFGameInstance::OverrideGameModeClass(TSubclassOf<AGameModeBase> GameModeClass, const FString& MapName, const FString& Options, const FString& Portal) const
{
	const bool bAsked = !UGameplayStatics::ParseOption(Options, TEXT("game")).IsEmpty();
	if (!bAsked && IsDedicatedServerInstance() && FPlatformMisc::GetEnvironmentVariable(TEXT("LANSHOOTER_MODE")).Equals(TEXT("overdrive"), ESearchCase::IgnoreCase))
	{
		return AFFOverdriveMode::StaticClass();
	}
	return Super::OverrideGameModeClass(GameModeClass, MapName, Options, Portal);
}

void UFFGameInstance::HostGame()
{
	bShowMainMenu = false;
	const FString Opt = FString::Printf(TEXT("listen?Team1=%s?Team2=%s"),
		*Save->HostTeam1.Replace(TEXT(" "), TEXT("_")), *Save->HostTeam2.Replace(TEXT(" "), TEXT("_")));
	UGameplayStatics::OpenLevel(this, MapPath, true, Opt);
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
	UGameplayStatics::OpenLevel(this, MapPath, true);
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
