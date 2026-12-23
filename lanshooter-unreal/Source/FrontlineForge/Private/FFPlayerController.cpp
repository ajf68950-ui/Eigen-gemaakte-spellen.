#include "FFPlayerController.h"
#include "FFGameMode.h"
#include "FFGameState.h"
#include "FFPlayerState.h"
#include "FFGameInstance.h"
#include "FFCharacter.h"
#include "FFMenus.h"
#include "Widgets/SWeakWidget.h"
#include "Framework/Application/SlateApplication.h"
#include "Engine/GameViewportClient.h"
#include "Engine/Engine.h"
#include "Engine/World.h"
#include "EngineUtils.h"

void AFFPlayerController::BeginPlay()
{
	Super::BeginPlay();
	if (!IsLocalController()) return;

	UFFGameInstance* GI = GetGameInstance<UFFGameInstance>();
	if (GI)
	{
		ServerSetProfile(GI->Profile()->PlayerName, GI->Profile()->Look);
		bSentProfile = true;
	}
	// Hoofdmenu bij het opstarten, anders meteen het teamscherm.
	ShowScreen(GetNetMode() == NM_Standalone ? EFFScreen::MainMenu : EFFScreen::Prematch);
}

void AFFPlayerController::EndPlay(const EEndPlayReason::Type Reason)
{
	if (ScreenWidget.IsValid() && GEngine && GEngine->GameViewport)
	{
		GEngine->GameViewport->RemoveViewportWidgetContent(ScreenWidget.ToSharedRef());
	}
	ScreenWidget.Reset();
	Super::EndPlay(Reason);
}

void AFFPlayerController::SetupInputComponent()
{
	Super::SetupInputComponent();
	InputComponent->BindAction("Scoreboard", IE_Pressed, this, &AFFPlayerController::OnScoreboardDown);
	InputComponent->BindAction("Scoreboard", IE_Released, this, &AFFPlayerController::OnScoreboardUp);
	InputComponent->BindAction("TeamMenu", IE_Pressed, this, &AFFPlayerController::OnTeamMenu);
	FInputActionBinding& P = InputComponent->BindAction("Pause", IE_Pressed, this, &AFFPlayerController::OnPause);
	P.bExecuteWhenPaused = true;
	// Toeschouwen (de vrije camera heeft eigen WASD/muis-besturing)
	InputComponent->BindAction("SpecNext", IE_Pressed, this, &AFFPlayerController::OnSpecNext);
	InputComponent->BindAction("SpecPrev", IE_Pressed, this, &AFFPlayerController::OnSpecPrev);
	InputComponent->BindAction("SpecFree", IE_Pressed, this, &AFFPlayerController::OnSpecFree);
}

void AFFPlayerController::PlayerTick(float DeltaTime)
{
	Super::PlayerTick(DeltaTime);
	if (!IsLocalController()) return;
	const bool bPlaying = GetPawn() && GetPawn()->IsA<AFFCharacter>();
	if (bPlaying)
	{
		SpectateTarget.Reset();
		if (GetViewTarget() != GetPawn()) SetViewTarget(GetPawn());
	}
	else if (SpectateTarget.IsValid())
	{
		// Speler die je bekijkt is dood? Dan door naar de volgende.
		const AFFCharacter* C = Cast<AFFCharacter>(SpectateTarget.Get());
		if (!C || C->bDead) CycleSpectate(1);
	}
}

// ------------------------------------------------------------------ schermen

void AFFPlayerController::ShowScreen(EFFScreen NewScreen)
{
	if (!IsLocalController() || !GEngine || !GEngine->GameViewport) return;
	if (ScreenWidget.IsValid())
	{
		GEngine->GameViewport->RemoveViewportWidgetContent(ScreenWidget.ToSharedRef());
		ScreenWidget.Reset();
	}
	Screen = NewScreen;
	TWeakObjectPtr<AFFPlayerController> Me(this);
	switch (NewScreen)
	{
	case EFFScreen::MainMenu: ScreenWidget = SNew(SFFMainMenu).Owner(Me); break;
	case EFFScreen::Prematch: ScreenWidget = SNew(SFFPrematch).Owner(Me); break;
	case EFFScreen::Pause:    ScreenWidget = SNew(SFFPauseMenu).Owner(Me); break;
	default: break;
	}

	AFFCharacter* C = Cast<AFFCharacter>(GetPawn());
	if (ScreenWidget.IsValid())
	{
		GEngine->GameViewport->AddViewportWidgetContent(ScreenWidget.ToSharedRef(), 10);
		FInputModeUIOnly Mode;
		Mode.SetWidgetToFocus(ScreenWidget);
		Mode.SetLockMouseToViewportBehavior(EMouseLockMode::DoNotLock);
		SetInputMode(Mode);
		SetShowMouseCursor(true);
		if (C) C->bInputBlocked = true;
		// Controller: focus op het menu zodat de D-pad/stick werkt
		FSlateApplication::Get().SetAllUserFocus(ScreenWidget, EFocusCause::SetDirectly);
	}
	else
	{
		SetInputMode(FInputModeGameOnly());
		SetShowMouseCursor(false);
		if (C) C->bInputBlocked = false;
	}
}

void AFFPlayerController::OnTeamMenu()
{
	if (Screen == EFFScreen::MainMenu) return;
	ShowScreen(Screen == EFFScreen::Prematch ? EFFScreen::None : EFFScreen::Prematch);
}

void AFFPlayerController::OnPause()
{
	if (Screen == EFFScreen::MainMenu) return;
	// Dit is een netwerkspel: het spel loopt door terwijl het menu open is.
	ShowScreen(Screen == EFFScreen::None ? EFFScreen::Pause : EFFScreen::None);
}

void AFFPlayerController::ApplySettingsToPawn(AFFCharacter* C)
{
	UFFGameInstance* GI = GetGameInstance<UFFGameInstance>();
	if (!C || !GI || !IsLocalController()) return;
	const UFFSaveGame* S = GI->Profile();
	C->MouseSensitivity = S->MouseSensitivity;
	C->PadSensitivity = S->PadSensitivity;
	C->bInvertY = S->bInvertY;
	C->BaseFov = S->Fov;
	C->bInputBlocked = Screen != EFFScreen::None;
	if (!C->bDead) C->SetFirstPerson(!S->bStartThirdPerson);
}

// ------------------------------------------------------------------ toeschouwen

void AFFPlayerController::CycleSpectate(int32 Dir)
{
	if (GetPawn() && GetPawn()->IsA<AFFCharacter>()) return;   // alleen als je zelf niet speelt
	TArray<AFFCharacter*> Alive;
	for (TActorIterator<AFFCharacter> It(GetWorld()); It; ++It)
	{
		if (!It->bDead) Alive.Add(*It);
	}
	if (Alive.Num() == 0) { OnSpecFree(); return; }
	int32 Index = Alive.IndexOfByKey(Cast<AFFCharacter>(SpectateTarget.Get()));
	Index = Index == INDEX_NONE ? 0 : (Index + Dir + Alive.Num()) % Alive.Num();
	SpectateTarget = Alive[Index];
	SetViewTargetWithBlend(Alive[Index], 0.25f);
}

void AFFPlayerController::OnSpecFree()
{
	SpectateTarget.Reset();
	if (APawn* P = GetPawnOrSpectator()) SetViewTarget(P);
}

// ------------------------------------------------------------------ RPC's

void AFFPlayerController::ServerRequestTeam_Implementation(uint8 Team)
{
	if (AFFGameMode* GM = GetWorld()->GetAuthGameMode<AFFGameMode>()) GM->RequestTeam(this, Team);
}

void AFFPlayerController::ServerRequestLoadout_Implementation(FName Weapon)
{
	if (AFFGameMode* GM = GetWorld()->GetAuthGameMode<AFFGameMode>()) GM->RequestLoadout(this, Weapon);
}

void AFFPlayerController::ServerSetProfile_Implementation(const FString& Name, const FFFCharacterLook& Look)
{
	AFFPlayerState* PS = GetPlayerState<AFFPlayerState>();
	if (!PS) return;
	FFFCharacterLook L = Look;
	L.Sanitize();
	PS->Look = L;
	PS->OnRep_Look();
	FString Clean = Name.TrimStartAndEnd().Left(20);
	if (!Clean.IsEmpty() && GetWorld()->GetAuthGameMode()) GetWorld()->GetAuthGameMode()->ChangeName(this, Clean, false);
}

void AFFPlayerController::ServerSetTeamName_Implementation(uint8 Team, const FString& Name)
{
	AFFPlayerState* PS = GetPlayerState<AFFPlayerState>();
	AFFGameMode* GM = GetWorld()->GetAuthGameMode<AFFGameMode>();
	if (!PS || !GM || PS->Team != Team) return;   // alleen je eigen team
	if (!GM->SetTeamName(Team, Name, false)) ClientMessageNL(TEXT("Dit team heeft al een naam."));
}

void AFFPlayerController::ServerAdmin_Implementation(const FString& Password, const FString& Command)
{
	if (AFFGameMode* GM = GetWorld()->GetAuthGameMode<AFFGameMode>())
	{
		ClientAdminReply(GM->HandleAdmin(this, Password, Command));
	}
}

void AFFPlayerController::ClientAdminReply_Implementation(const FString& Text)
{
	ClientMessageNL(Text);
}

void AFFPlayerController::FFAdmin(const FString& Args)
{
	FString Pass, Rest;
	if (!Args.Split(TEXT(" "), &Pass, &Rest)) { Pass = Args; }
	ServerAdmin(Pass, Rest);
}

void AFFPlayerController::ClientMessageNL(const FString& Text)
{
	// Op de server voor een andere speler? Dan via een client-RPC.
	if (!IsLocalController()) { ClientAdminReply(Text); return; }
	LastMessage = Text;
	LastMessageTime = FPlatformTime::Seconds();
}
