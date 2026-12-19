"use client";

import { useEffect } from "react";

export function GlobalStyles() {
  useEffect(() => {
    // iOS keyboard handling - scroll focused input into view
    const handleFocus = (e: FocusEvent) => {
      const target = e.target as HTMLElement;
      if (
        target.tagName === "INPUT" ||
        target.tagName === "TEXTAREA" ||
        target.tagName === "SELECT"
      ) {
        // Use requestAnimationFrame for smoother scrolling that doesn't fight momentum
        requestAnimationFrame(() => {
          target.scrollIntoView({ block: "center" });
        });
      }
    };

    document.addEventListener("focusin", handleFocus);
    return () => document.removeEventListener("focusin", handleFocus);
  }, []);

  return null;
}
