
const USER_KEY = "tradeflow.user";

export function getUser(): string {
  if (typeof window === "undefined") {
    return "";
  }

  return window.localStorage.getItem(USER_KEY) ?? "";
}

export function setUser(name: string): void {
  if (typeof window === "undefined") {
    return;
  }

  const value = name.trim().slice(0, 64);

  if (value) {
    window.localStorage.setItem(USER_KEY, value);
  } else {
    window.localStorage.removeItem(USER_KEY);
  }
}

export function userHeaders(): Record<string, string> {
  const name = getUser().trim().slice(0, 64);

  return name ? { "X-User": name } : {};
}
