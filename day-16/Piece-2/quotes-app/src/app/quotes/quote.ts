// Matches one quote from the API. Both GET /api/quotes (an array of these)
// and GET /api/quotes/{id} (a single one) return this same shape,
// serialized by ASP.NET Core with camelCase names.
export interface Quote {
  id: number;
  author: string;
  text: string;
  createdAt: string; // UTC DateTime as an ISO string, sent without a "Z"
  ownerId: string | null; // C# string? -> null for quotes created before ownership existed
}
