// Matches one item of the JSON array returned by GET /api/quotes
// (C# Quote model, serialized by ASP.NET Core with camelCase names).
// ownerId exists in the API response too, but this app does not use it.
export interface Quote {
  id: number;
  author: string;
  text: string;
  createdAt: string; // DateTime arrives as an ISO date string
}
