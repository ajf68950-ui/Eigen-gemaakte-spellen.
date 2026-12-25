#include "FFGoals.h"

const TArray<FFModeInfo>& FFGoals::Modes()
{
	static const TArray<FFModeInfo> M = {
		{ Rescue, TEXT("Redding"), TEXT("Zoek vermiste mensen en breng ze naar jullie ophaalpunt. Eerste team met 7 geredde mensen wint."), 7 },
		{ Flag, TEXT("Vlaggenroof"), TEXT("Pak de vlag van de ander en breng hem naar je eigen vlag. Eerste team met 3 vlaggen wint."), 3 },
		{ Zones, TEXT("Zones"), TEXT("Verover en bewaak zone A, B en C. Elke zone levert punten op. Eerste team met 150 punten wint."), 150 },
		{ LastTeam, TEXT("Laatste Team"), TEXT("E\u00e9n leven per ronde. Het team dat overblijft wint de ronde. Eerste team met 4 rondes wint."), 4 },
		{ FName("overdrive"), TEXT("Overdrive"), TEXT("Ieder voor zich. Snel bewegen, wapens en powerups oppakken. Eerste met 30 frags wint."), 30 },
	};
	return M;
}

const FFModeInfo* FFGoals::Find(FName Id)
{
	return Modes().FindByPredicate([Id](const FFModeInfo& M) { return M.Id == Id; });
}

bool FFGoals::IsGoalMode(FName Id) { return Id == Rescue || Id == Flag || Id == Zones || Id == LastTeam; }

int32 FFGoals::LostCount(int32 Players) { return FMath::Clamp(3 + Players / 4, MinLost, MaxLost); }

bool FFGoals::Near(const FVector& A, const FVector& B, float Radius)
{
	return FVector::DistSquared2D(A, B) <= double(Radius) * Radius && FMath::Abs(A.Z - B.Z) <= MaxHeight;
}
