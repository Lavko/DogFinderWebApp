namespace DogFinderApi.Authentication;

public sealed record AccountResult(AccountOutcome Outcome, ApplicationUser? User = null);
