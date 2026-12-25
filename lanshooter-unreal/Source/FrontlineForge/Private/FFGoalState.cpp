#include "FFGoalState.h"
#include "FFGoal.h"
#include "FFMenus.h"
#include "FFOverdriveFx.h"
#include "FFPlayerController.h"
#include "FFPlayerState.h"
#include "Engine/World.h"
#include "EngineUtils.h"
#include "Net/UnrealNetwork.h"

void AFFGoalState::BeginPlay()
{
	Super::BeginPlay();
	if (GetNetMode() != NM_DedicatedServer) Fx = GetWorld()->SpawnActor<AFFOverdriveFx>();
}

void AFFGoalState::GetLifetimeReplicatedProps(TArray<FLifetimeProperty>& OutLifetimeProps) const
{
	Super::GetLifetimeReplicatedProps(OutLifetimeProps);
	DOREPLIFETIME(AFFGoalState, Mode);
	DOREPLIFETIME(AFFGoalState, Phase);
}

const FFModeInfo& AFFGoalState::Info() const
{
	const FFModeInfo* M = FFGoals::Find(Mode);
	return M ? *M : FFGoals::Modes()[0];
}

TArray<AFFGoal*> AFFGoalState::Goals() const
{
	TArray<AFFGoal*> Out;
	for (TActorIterator<AFFGoal> It(GetWorld()); It; ++It) if (IsValid(*It)) Out.Add(*It);
	Out.Sort([](const AFFGoal& A, const AFFGoal& B) { return A.Kind != B.Kind ? A.Kind < B.Kind : A.Sub < B.Sub; });
	return Out;
}

void AFFGoalState::MulticastNews_Implementation(const FString& Text, uint8 Team)
{
	UE_LOG(LogTemp, Display, TEXT("[Doelen] %s"), *Text);
	AFFPlayerController* PC = Cast<AFFPlayerController>(GetWorld()->GetFirstPlayerController());
	if (!PC || !PC->IsLocalController()) return;
	const AFFPlayerState* PS = PC->GetPlayerState<AFFPlayerState>();
	const uint8 Mine = PS ? PS->Team : 0;
	const bool bGood = Team == Mine;
	PC->BigNote.Text = Text;
	PC->BigNote.Until = FPlatformTime::Seconds() + 3.0;
	PC->BigNote.bBig = false;
	PC->BigNote.Color = Team == 0 || Mine == 0 ? FFUI::Accent : (bGood ? FLinearColor(0.45f, 0.9f, 0.4f) : FLinearColor(1.f, 0.45f, 0.35f));
	if (Fx) Fx->Sound2D(Team == 0 || Mine == 0 ? FName("info") : (bGood ? FName("lead") : FName("behind")));
}
