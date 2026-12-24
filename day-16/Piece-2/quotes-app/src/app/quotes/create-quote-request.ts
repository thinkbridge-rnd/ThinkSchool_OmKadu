// Body of POST /api/quotes. Only these two fields: the server sets id, createdAt and ownerId.
export interface CreateQuoteRequest {
  author: string;
  text: string;
}

// Same limits as Quote.cs in the API (checked after the server trims the value).
export const QUOTE_LIMITS = {
  authorMin: 2,
  authorMax: 100,
  textMin: 5,
  textMax: 500,
};
