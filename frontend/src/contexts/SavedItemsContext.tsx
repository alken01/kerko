"use client";

import React, {
  createContext,
  useContext,
  useEffect,
  useMemo,
  useState,
  useCallback,
} from "react";
import {
  SavedItem,
  SavedItemType,
  generateItemKey,
} from "@/types/saved";
import {
  PatronazhistResponse,
  PersonResponse,
  RrogatResponse,
  TargatResponse,
} from "@/types/kerko";
import * as storage from "@/services/storage";

interface SavedItemsContextType {
  savedItems: SavedItem[];
  savedCount: number;
  saveItem: (
    type: SavedItemType,
    data: PersonResponse | RrogatResponse | TargatResponse | PatronazhistResponse
  ) => Promise<boolean>;
  removeItem: (id: string) => Promise<void>;
  removeItemByKey: (key: string) => Promise<void>;
  isItemSaved: (
    type: SavedItemType,
    data: PersonResponse | RrogatResponse | TargatResponse | PatronazhistResponse
  ) => boolean;
  /** True when IndexedDB is unavailable (private browsing, quota, …). */
  storageError: boolean;
}

const SavedItemsContext = createContext<SavedItemsContextType | undefined>(
  undefined
);

export function SavedItemsProvider({
  children,
}: {
  children: React.ReactNode;
}) {
  const [savedItems, setSavedItems] = useState<SavedItem[]>([]);
  const savedKeys = useMemo(() => new Set(savedItems.map((item) => item.key)), [savedItems]);
  const [storageError, setStorageError] = useState(false);

  const refreshSavedItems = useCallback(async () => {
    try {
      const items = await storage.getAllSavedItems();
      setSavedItems(items);
      setStorageError(false);
    } catch (error) {
      console.error("Failed to load saved items:", error);
      setStorageError(true);
    }
  }, []);

  useEffect(() => {
    refreshSavedItems();
  }, [refreshSavedItems]);

  const saveItem = useCallback(
    async (
      type: SavedItemType,
      data: PersonResponse | RrogatResponse | TargatResponse | PatronazhistResponse
    ): Promise<boolean> => {
      const item = await storage.saveItem(type, data);
      if (item) {
        setSavedItems((prev) => [item, ...prev]);
        return true;
      }
      return false;
    },
    []
  );

  const removeItem = useCallback(async (id: string) => {
    await storage.removeItem(id);
    setSavedItems((prev) => prev.filter((i) => i.id !== id));
  }, []);

  const removeItemByKey = useCallback(async (key: string) => {
    await storage.removeItemByKey(key);
    setSavedItems((prev) => prev.filter((i) => i.key !== key));
  }, []);

  const isItemSaved = useCallback(
    (
      type: SavedItemType,
      data: PersonResponse | RrogatResponse | TargatResponse | PatronazhistResponse
    ): boolean => {
      const key = generateItemKey(type, data);
      return savedKeys.has(key);
    },
    [savedKeys]
  );

  return (
    <SavedItemsContext.Provider
      value={{
        savedItems,
        savedCount: savedItems.length,
        saveItem,
        removeItem,
        removeItemByKey,
        isItemSaved,
        storageError,
      }}
    >
      {children}
    </SavedItemsContext.Provider>
  );
}

export function useSavedItems() {
  const context = useContext(SavedItemsContext);
  if (context === undefined) {
    throw new Error("useSavedItems must be used within a SavedItemsProvider");
  }
  return context;
}
