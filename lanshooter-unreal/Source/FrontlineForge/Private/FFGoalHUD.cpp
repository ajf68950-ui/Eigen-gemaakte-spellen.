#include "FFHUD.h"
#include "FFCharacter.h"
#include "FFGoal.h"
#include "FFGoalState.h"
#include "FFPlayerController.h"
#include "FFPlayerState.h"
#include "Engine/Canvas.h"
#include "Engine/World.h"
#include "EngineUtils.h"

// HUD van Redding, Vlaggenroof, Zones en Laatste Team: wat je moet doen, meldingen,
// voortgangsbalk en wijzers naar doelen (blijven aan de rand als ze buiten beeld zijn).

static const FLinearColor GoalText(0.92f, 0.9f, 0.85f);
static const FLinearColor GoalGood(0.45f, 0.9f, 0.4f);
static const FLinearColor GoalLost(1.f, 0.8f, 0.25f);

static FLinearColor GoalTeamColor(uint8 Team)
{
	return Team == 1 ? FLinearColor(0.35f, 0.55f, 1.f) : (Team == 2 ? FLinearColor(1.f, 0.38f, 0.3f) : FLinearColor::White);
}

void AFFHUD::Task(const FString& Text) { Txt(Text, Canvas->ClipX * 0.5f, 92.f * S, GoalText, 1.f, true); }

void AFFHUD::Bar(const FString& Text, float Part)
{
	const float X = Canvas->ClipX * 0.5f - 160.f * S, Y = Canvas->ClipY * 0.6f;
	DrawRect(FLinearColor(0, 0, 0, 0.55f), X, Y, 320.f * S, 30.f * S);
	DrawRect(FLinearColor(0.95f, 0.62f, 0.18f, 0.85f), X, Y, 320.f * S * FMath::Clamp(Part, 0.f, 1.f), 30.f * S);
	Txt(Text, Canvas->ClipX * 0.5f, Y + 5.f * S, FLinearColor::White, 0.85f, true);
}

/** Naam en afstand op de plek van het doel, of aan de rand als het buiten beeld is. */
void AFFHUD::Pointer(AFFPlayerController* PC, const FVector& World, const FString& Title, const FLinearColor& Color)
{
	FVector Eye;
	FRotator View;
	PC->GetPlayerViewPoint(Eye, View);
	const float Fov = PC->PlayerCameraManager ? PC->PlayerCameraManager->GetFOVAngle() : 90.f;
	const FVector Local = View.UnrotateVector(World - Eye);
	const double Half = FMath::Tan(FMath::DegreesToRadians(Fov * 0.5)) * FMath::Max(FMath::Abs(Local.X), 1.0) * 2.0;
	FVector2D P(Local.Y / Half, -Local.Z / Half * Canvas->ClipX / Canvas->ClipY);
	if (Local.X < 0.0) P = FVector2D(P.X, FMath::Max(P.Y, 0.1)) * 10.0;       // achter je: onderaan het scherm
	const double Over = FMath::Max(FMath::Abs(P.X) / 0.44, P.Y < 0.0 ? -P.Y / 0.32 : P.Y / 0.33);
	if (Over > 1.0) P /= Over;
	const double Dz = World.Z - Eye.Z;
	const TCHAR* Level = Dz > 300.0 ? TEXT(", boven") : (Dz < -250.0 ? TEXT(", beneden") : TEXT(""));
	const float X = float(P.X + 0.5) * Canvas->ClipX, Y = float(P.Y + 0.5) * Canvas->ClipY;
	const FLinearColor C = Color.CopyWithNewOpacity(Over > 1.0 ? 0.75f : 0.95f);
	Txt(Title, X, Y, C, 0.85f, true);
	Txt(FString::Printf(TEXT("%d m%s"), FMath::RoundToInt32(FVector::Dist(Eye, World) / 100.0), Level), X, Y + 20.f * S, C, 0.75f, true);
}

void AFFHUD::DrawGoals(AFFPlayerController* PC, AFFGoalState* GS)
{
	const AFFPlayerState* Me = PC->GetPlayerState<AFFPlayerState>();
	const double Left = PC->BigNote.Until - FPlatformTime::Seconds();
	if (Left > 0.0) Txt(PC->BigNote.Text, Canvas->ClipX * 0.5f, Canvas->ClipY * 0.24f, PC->BigNote.Color.CopyWithNewOpacity(float(FMath::Min(1.0, Left * 2.0))), 1.5f, true);
	if (GS->WinnerTeam != 0 || PC->IsScoreboardHeld()) return;
	const uint8 Mine = Me ? Me->Team : 0;
	if (GS->Mode == FFGoals::Rescue) DrawRescue(PC, GS, Mine);
	else if (GS->Mode == FFGoals::Flag) DrawFlags(PC, GS, Mine);
	else if (GS->Mode == FFGoals::Zones) DrawZones(PC, GS);
	else DrawLastTeam(GS);
}

void AFFHUD::DrawRescue(AFFPlayerController* PC, AFFGoalState* GS, uint8 Mine)
{
	const AFFPlayerState* Me = PC->GetPlayerState<AFFPlayerState>();
	const TArray<AFFGoal*> Goals = GS->Goals();
	int32 Missing = 0, With = 0;
	for (const AFFGoal* G : Goals)
	{
		if (G->GetKind() != EFFGoalKind::Person) continue;
		if (G->GetState() != EFFGoalState::Moving) Missing++;
		else if (Me && G->Who == Me) With++;
	}
	for (const AFFGoal* G : Goals)
	{
		const FVector At = G->Pos;
		if (G->GetKind() == EFFGoalKind::Rescue)
		{
			if (With > 0 && G->Team == Mine) Pointer(PC, At + FVector(0, 0, 160), TEXT("Ophaalpunt"), GoalGood);
		}
		else if (G->GetState() == EFFGoalState::Dropped) Pointer(PC, At + FVector(0, 0, 150), TEXT("Vermiste"), GoalLost);
		else if (G->GetState() == EFFGoalState::Finding && Me && G->Who == Me) Bar(TEXT("Helpen..."), G->Progress);
	}
	if (With > 0) Task(With == 1 ? FString(TEXT("Breng de vermiste naar jullie ophaalpunt")) : FString::Printf(TEXT("Breng %d vermisten naar jullie ophaalpunt"), With));
	else Task(FString::Printf(TEXT("Zoek vermisten: nog %d. Luister naar geroep."), Missing));
}

void AFFHUD::DrawFlags(AFFPlayerController* PC, AFFGoalState* GS, uint8 Mine)
{
	const AFFPlayerState* Me = PC->GetPlayerState<AFFPlayerState>();
	const AFFGoal* Own = nullptr;
	const AFFGoal* Other = nullptr;
	for (const AFFGoal* G : GS->Goals())
	{
		(G->Team == Mine ? Own : Other) = G;
		if (Me && G->Who == Me) continue;
		const TCHAR* Name = G->GetState() == EFFGoalState::Moving ? TEXT("Vlag onderweg") : (G->GetState() == EFFGoalState::Dropped ? TEXT("Vlag op de grond") : TEXT("Vlag"));
		Pointer(PC, G->GetActorLocation() + FVector(0, 0, 260), Name, GoalTeamColor(G->Team));
	}
	if (!Own || !Other) return;                                // toeschouwer
	const bool bHome = Own->GetState() == EFFGoalState::Idle;
	if (Me && Other->Who == Me) Task(bHome ? TEXT("Breng de vlag naar jullie eigen vlag") : TEXT("Eerst moet jullie eigen vlag terug zijn"));
	else if (!bHome) Task(TEXT("Jullie vlag is weg: haal hem terug"));
	else Task(Other->GetState() == EFFGoalState::Moving ? TEXT("Bescherm de drager van de vlag") : TEXT("Pak de vlag van de tegenstander"));
}

void AFFHUD::DrawZones(AFFPlayerController* PC, AFFGoalState* GS)
{
	const AFFCharacter* C = Cast<AFFCharacter>(PC->GetPawn());
	const TArray<AFFGoal*> Goals = GS->Goals();
	for (int32 k = 0; k < Goals.Num(); k++)
	{
		const AFFGoal* G = Goals[k];
		const float Box = 46.f * S, X = Canvas->ClipX * 0.5f + (k - (Goals.Num() - 1) * 0.5f) * 56.f * S - Box * 0.5f, Y = 92.f * S;
		const bool bFight = G->GetState() == EFFGoalState::Finding;
		const float Alpha = bFight ? 0.4f + 0.4f * FMath::Abs(FMath::Sin(float(FMath::Fmod(GetWorld()->GetTimeSeconds(), 1000.0)) * 6.f)) : 0.85f;
		const float Fill = Box * FMath::Abs(G->Progress);
		DrawRect(FLinearColor(0, 0, 0, 0.5f), X, Y, Box, Box);
		DrawRect(GoalTeamColor(G->Progress > 0.f ? 1 : 2).CopyWithNewOpacity(Alpha), X, Y + Box - Fill, Box, Fill);
		Txt(G->Letter(), X + Box * 0.5f, Y + 9.f * S, FLinearColor::White, 1.2f, true);
		if (!C || C->bDead || !FFGoals::Near(C->GetFeet(), G->Pos, G->Radius)) Pointer(PC, FVector(G->Pos) + FVector(0, 0, 200), TEXT("Zone ") + G->Letter(), GoalTeamColor(G->Team));
		else if (bFight) Bar(TEXT("Omstreden"), FMath::Abs(G->Progress));
		else if (G->GetState() == EFFGoalState::Moving) Bar(TEXT("Veroveren..."), FMath::Abs(G->Progress));
	}
}

void AFFHUD::DrawLastTeam(AFFGoalState* GS)
{
	if (GS->GetPhase() == EFFGoalPhase::Warmup) { Task(TEXT("Wachten op tegenstanders")); return; }
	int32 Up[3] = { 0, 0, 0 };
	for (TActorIterator<AFFCharacter> It(GetWorld()); It; ++It)
	{
		const AFFPlayerState* PS = It->GetPlayerState<AFFPlayerState>();
		if (PS && !It->bDead && PS->Team <= 2) Up[PS->Team]++;
	}
	Task(FString::Printf(TEXT("In leven:  %d  tegen  %d"), Up[1], Up[2]));
}
