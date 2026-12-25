#pragma once

#include "CoreMinimal.h"
#include "Engine/GameInstance.h"
#include "GameFramework/SaveGame.h"
#include "FFTypes.h"
#include "FFGameInstance.generated.h"

/** Alles wat de speler lokaal bewaart (Saved/SaveGames/FFProfile.sav). */
UCLASS()
class FRONTLINEFORGE_API UFFSaveGame : public USaveGame
{
	GENERATED_BODY()
public:
	UPROPERTY() FString PlayerName;
	UPROPERTY() FFFCharacterLook Look;
	UPROPERTY() FName LastWeapon = "rifle";
	UPROPERTY() FString LastServer = TEXT("127.0.0.1");
	// Instellingen
	UPROPERTY() float MouseSensitivity = 1.f;
	UPROPERTY() float PadSensitivity = 1.f;
	UPROPERTY() bool bInvertY = false;
	UPROPERTY() float Fov = 90.f;
	UPROPERTY() int32 Quality = 0;         // 0 Laag, 1 Midden, 2 Hoog (standaard Laag voor de OptiPlex)
	UPROPERTY() float ResolutionScale = 85.f;
	UPROPERTY() bool bFullscreen = true;
	UPROPERTY() float Volume = 0.8f;
	UPROPERTY() bool bStartThirdPerson = false;
	// Admin (alleen lokaal: beschermt het admin-scherm op deze pc)
	UPROPERTY() FString AdminSalt;
	UPROPERTY() FString AdminHash;
	UPROPERTY() FString AdminServerPassword;   // wachtwoord van de dedicated server (LANSHOOTER_ADMIN_PASSWORD)
	UPROPERTY() FString HostTeam1 = TEXT("Team 1");
	UPROPERTY() FString HostTeam2 = TEXT("Team 2");
	UPROPERTY() int32 HostScoreLimit = 50;
	UPROPERTY() int32 MapChoice = 0;       // plek in MapList (FFGameInstance.cpp)
	UPROPERTY() int32 ModeChoice = 0;      // plek in FFGoals::Modes()
};

UCLASS()
class FRONTLINEFORGE_API UFFGameInstance : public UGameInstance
{
	GENERATED_BODY()

public:
	virtual void Init() override;
	virtual void OnStart() override;
	/** Gekozen level voor Spelen, Overdrive en zelf hosten. */
	FName CurrentMap() const;
	FText CurrentMapName() const;
	void StepMap(int32 Dir);
	/** Gekozen modus om tegen bots te spelen. */
	const struct FFModeInfo& CurrentMode() const;
	void StepMode(int32 Dir);
	/** LANSHOOTER_MODE=overdrive, redding, vlag, zones of laatste start een server in die modus (?game= in de URL gaat voor). */
	virtual TSubclassOf<AGameModeBase> OverrideGameModeClass(TSubclassOf<AGameModeBase> GameModeClass, const FString& MapName, const FString& Options, const FString& Portal) const override;

	UFFSaveGame* Profile() const { return Save; }
	void SaveProfile();
	/** Grafische kwaliteit, resolutie en volledig scherm toepassen. */
	void ApplyGraphics();

	// ---- Hoofdmenu-acties ----
	/** Hoofdmenu tonen bij het laden van de volgende map? */
	bool bShowMainMenu = true;
	void PlaySolo();                          // eigen spel (listen server, anderen kunnen meedoen)
	void PlayBots();                          // gekozen modus met bots; anderen kunnen meedoen via je IP
	void HostGame();                          // zelfde als solo, met teamnamen uit het admin-scherm
	void JoinServer(const FString& Address);
	void ReturnToMainMenu();

	// ---- Admin-wachtwoord (lokaal) ----
	bool HasAdminPassword() const;
	void SetAdminPassword(const FString& Password);
	bool CheckAdminPassword(const FString& Password) const;

private:
	int32 CurrentMapIndex() const;
	UPROPERTY() TObjectPtr<UFFSaveGame> Save;
	static FString HashPassword(const FString& Salt, const FString& Password);
};
