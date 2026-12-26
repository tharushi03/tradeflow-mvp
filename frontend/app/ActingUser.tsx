
"use client";

import { useState } from "react";
import { getUser, setUser } from "../lib/user";

export default function ActingUser() {
  const [name, setName] = useState("");
  const [savedName, setSavedName] = useState("");
  const [loaded, setLoaded] = useState(false);

  function loadName() {
    if (!loaded) {
      const current = getUser();
      setName(current);
      setSavedName(current);
      setLoaded(true);
    }
  }

  function saveName() {
    setUser(name);
    const current = getUser();
    setName(current);
    setSavedName(current);
    setLoaded(true);
  }

  return (
    <section
      style={{
        padding: "1rem",
        marginBottom: "1.5rem",
        border: "1px solid #d1d5db",
        borderRadius: "8px",
      }}
    >
      <form
        onSubmit={(event) => {
          event.preventDefault();
          saveName();
        }}
        style={{
          display: "flex",
          alignItems: "center",
          gap: "0.75rem",
          flexWrap: "wrap",
        }}
      >
        <label htmlFor="acting-user">
          Acting user (MVP):
        </label>

        <input
          id="acting-user"
          type="text"
          value={name}
          onFocus={loadName}
          onChange={(event) => setName(event.target.value)}
          maxLength={64}
          placeholder="Enter your name"
          style={{
            padding: "0.5rem",
            border: "1px solid #9ca3af",
            borderRadius: "4px",
          }}
        />

        <button
          type="submit"
          style={{
            padding: "0.5rem 1rem",
            cursor: "pointer",
          }}
        >
          Save
        </button>
      </form>

      <p style={{ fontSize: "0.85rem", marginBottom: 0 }}>
        {loaded
          ? `Current acting user: ${savedName || "anonymous"}. `
          : "Select the name field to load your saved name. "}
        This identity is not authenticated.
      </p>
    </section>
  );
}
