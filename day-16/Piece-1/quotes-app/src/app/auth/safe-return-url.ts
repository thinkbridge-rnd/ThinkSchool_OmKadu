// returnUrl comes from the address bar, so anyone can type anything there.
// Only allow a path inside this app; otherwise go to the list.
export function safeReturnUrl(url: string | null): string {
  const isInternal =
    !!url &&
    url.startsWith('/') && // a path, not "https://evil.com"
    !url.startsWith('//') && // "//evil.com" is another site
    !url.includes('\\') && // browsers can read "\" as "/"
    !url.startsWith('/login'); // would loop back to the login page

  return isInternal ? url : '/quotes';
}
