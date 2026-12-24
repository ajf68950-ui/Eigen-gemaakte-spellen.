#pragma once

#include "CoreMinimal.h"
#include "GameFramework/PlayerController.h"
#include "FFTypes.h"
#include "FFPlayerController.generated.h"

class AFFCharacter;
class SWidget;

/** Welk scherm er over het spel ligt. */
enum class EFFScreen : uint8 { None, MainMenu, Prematch, Pause };

/**
 * Speler-controller: verbindt menu's met de server (team, wapen, uiterlijk,
 * naam, teamnaam, admin) en regelt toeschouwen (volgende/vorige speler).
 */
UCLASS()
class FRONTLINEFORGE_API AFFPlayerController : public APlayerController
{
	GENERATED_BODY()

public:
	virtual void BeginPlay() override;
	virtual void EndPlay(const EEndPlayReason::Type Reason) override;
	virtual void SetupInputComponent() override;
	virtual void PlayerTick(float DeltaTime) override;

	// ---- naar de server ----
	UFUNCTION(Server, Reliable) void ServerRequestTeam(uint8 Team);
	UFUNCTION(Server, Reliable) void ServerRequestLoadout(FName Weapon);
	UFUNCTION(Server, Reliable) void ServerSetProfile(const FString& Name, const FFFCharacterLook& Look);
	UFUNCTION(Server, Reliable) void ServerSetTeamName(uint8 Team, const FString& Name);
	UFUNCTION(Server, Reliable) void ServerAdmin(const FString& Password, const FString& Command);
	UFUNCTION(Client, Reliable) void ClientAdminReply(const FString& Text);

	/** Admin-opdracht vanuit de console (~): FFAdmin wachtwoord teamname 1 Rood */
	UFUNCTION(Exec) void FFAdmin(const FString& Args);

	void ClientMessageNL(const FString& Text);

	/** Melding van Overdrive. Kind = pick, frag, medal, lead, behind, power_up of power_taken. */
	UFUNCTION(Client, Reliable) void ClientOverdrive(const FString& Text, FName Kind, FName Item);
	struct FNote { FString Text; double Until = 0.0; FLinearColor Color = FLinearColor::White; bool bBig = false; };
	FNote BigNote, SmallNote, PickNote;

	// ---- schermen ----
	void ShowScreen(EFFScreen Screen);
	EFFScreen GetScreen() const { return Screen; }
	void ApplySettingsToPawn(AFFCharacter* C);
	bool IsScoreboardHeld() const { return bScoreboard; }
	const FString& GetLastMessage(double& OutTime) const { OutTime = LastMessageTime; return LastMessage; }

	/** Wie bekijk ik als toeschouwer? (nullptr = vrij vliegen) */
	APawn* GetSpectateTarget() const { return SpectateTarget.Get(); }

protected:
	void OnScoreboardDown() { bScoreboard = true; }
	void OnScoreboardUp() { bScoreboard = false; }
	void OnTeamMenu();
	void OnPause();
	void OnSpecNext() { CycleSpectate(1); }
	void OnSpecPrev() { CycleSpectate(-1); }
	void OnSpecFree();
	void CycleSpectate(int32 Dir);

	EFFScreen Screen = EFFScreen::None;
	TSharedPtr<SWidget> ScreenWidget;
	bool bScoreboard = false;
	FString LastMessage;
	double LastMessageTime = -100.0;
	TWeakObjectPtr<APawn> SpectateTarget;
	bool bSentProfile = false;
};
