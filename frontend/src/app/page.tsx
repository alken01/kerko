"use client";

import { useState, useEffect, useCallback, Suspense } from "react";
import { SearchForm } from "@/components/SearchForm";
import { SearchResultsTabs } from "@/components/SearchResultsTabs";
import { SavedItemsPanel } from "@/components/SavedItemsPanel";
import { GlobalStyles } from "@/components/GlobalStyles";
import { ThemeToggle } from "@/components/ui/theme-toggle";
import { LanguageSwitcher } from "@/components/ui/language-switcher";
import { AdminLink } from "@/components/ui/admin-link";
import { SkeletonGrid } from "@/components/SkeletonCard";
import { SearchResponse, TargatSearchResponse, PatronazhistSearchResponse, TabType } from "@/types/kerko";
import { Alert, AlertDescription } from "@/components/ui/alert";
import { readSearch, resultTab, SearchSession, type Search } from "@/services/searchSession";
import { ApiService } from "@/services/api";
import { useSearchParams } from "next/navigation";
import { useTranslation } from "@/i18n/TranslationContext";
import { SEARCH_ERROR_KEY } from "@/lib/constants";

type AllSearchResults = SearchResponse | TargatSearchResponse | PatronazhistSearchResponse;

function SearchContent() {
  const searchParams = useSearchParams();
  const { t } = useTranslation();
  const [searchResults, setSearchResults] = useState<AllSearchResults | null>(null);
  const [isLoading, setIsLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [activeTab, setActiveTab] = useState<TabType>("person");
  const [session] = useState(() => new SearchSession());
  const [search, setSearch] = useState<Search | null>(null);
  const isTargaSearch = search?.type === "targa";
  const isTelefonSearch = search?.type === "telefon";
  const [maidenNameHint, setMaidenNameHint] = useState(false);

  // Auto-dismiss errors after 5 seconds
  useEffect(() => {
    if (!error) return;
    const timer = setTimeout(() => setError(null), 5000);
    return () => clearTimeout(timer);
  }, [error]);

  const handleClear = useCallback(() => {
    session.cancel();
    setIsLoading(false);
    setSearchResults(null);
    setSearch(null);
    setError(null);
    setMaidenNameHint(false);
    setActiveTab("person");
  }, [session]);

  // Keyboard shortcuts (PRD 5.8)
  useEffect(() => {
    const handleKeyDown = (e: KeyboardEvent) => {
      if (e.key === "/") {
        const tag = (document.activeElement as HTMLElement)?.tagName;
        if (tag === "INPUT" || tag === "TEXTAREA" || tag === "SELECT") return;
        e.preventDefault();
        const input = document.querySelector<HTMLInputElement>(
          "form input:not([disabled])"
        );
        input?.focus();
      }
    };

    document.addEventListener("keydown", handleKeyDown);
    return () => document.removeEventListener("keydown", handleKeyDown);
  }, []);

  const runSearch = useCallback((query: Search, page = 1, pagingTab?: TabType) => {
    setIsLoading(true);
    setError(null);
    setSearchResults(null);
    setActiveTab(resultTab(query, pagingTab));
    setSearch(query);

    void session.run<AllSearchResults>(
      (signal) => {
        switch (query.type) {
          case "person":
            return ApiService.searchPerson(query.emri, query.mbiemri, page, signal);
          case "targa":
            return ApiService.searchTarga(query.targa, page, signal);
          case "telefon":
            return ApiService.searchTelefon(query.telefon, page, signal);
        }
      },
      setSearchResults,
      (err) => setError(err instanceof Error ? err.message : SEARCH_ERROR_KEY),
      () => setIsLoading(false)
    );
  }, [session]);

  useEffect(() => {
    const query = readSearch(searchParams);
    if (query) {
      setMaidenNameHint(searchParams.get("hint") === "mbiemri");
      runSearch(query);
    } else {
      handleClear();
    }
    return () => session.cancel();
  }, [searchParams, runSearch, handleClear, session]);

  const handlePageChange = (page: number) => {
    if (search) runSearch(search, page, activeTab);
  };

  return (
    <>
      <div className="max-w-md mx-auto">
        <SearchForm
          onClear={handleClear}
          isLoading={isLoading}
        />
      </div>

      <div>
        {isLoading && <SkeletonGrid count={4} isTargaSearch={isTargaSearch} isTelefonSearch={isTelefonSearch} />}

        {error && !isLoading && (
          error === "errors.noResults" ? (
            <div className="max-w-md mx-auto text-center py-8 space-y-3">
              <div className="text-4xl">:/</div>
              <p className="text-text-secondary text-sm">{t(error)}</p>
              <p className="text-text-tertiary text-xs">{t("errors.tryDifferentSearch")}</p>
            </div>
          ) : (
            <Alert
              variant="destructive"
              className="max-w-md mx-auto"
            >
              <AlertDescription>{t(error)}</AlertDescription>
            </Alert>
          )
        )}

        {maidenNameHint && searchResults && !isLoading && (
          <div className="flex justify-center">
            <div className="w-fit rounded-lg border border-yellow-500/50 bg-yellow-50 dark:bg-yellow-950/20 px-4 py-2 text-center">
              <p className="text-yellow-800 dark:text-yellow-200 text-xs">
                {t("search.maidenNameHint")}
              </p>
            </div>
          </div>
        )}

        {searchResults && !isLoading && (
          <SearchResultsTabs
            searchResults={searchResults}
            activeTab={activeTab}
            onTabChange={setActiveTab}
            onPageChange={handlePageChange}
            isTargaSearch={isTargaSearch}
            isTelefonSearch={isTelefonSearch}
            searchTerms={search?.type === "person" ? search : undefined}
          />
        )}
      </div>

      <SavedItemsPanel />
    </>
  );
}

export default function Home() {
  const { t } = useTranslation();

  return (
    <div className="min-h-screen bg-surface-primary overflow-x-hidden touch-manipulation">
      <GlobalStyles />

      <main className="container mx-auto py-6 space-y-4 px-4 md:px-6">
        {/* Title with language and theme toggles */}
        <div className="max-w-md mx-auto flex items-center justify-center relative">
          <h1 className="text-3xl font-bold tracking-tight text-text-primary">
            {t("app.title")}
          </h1>
          <div className="absolute right-0 flex items-center gap-2">
            <AdminLink />
            <LanguageSwitcher />
            <ThemeToggle />
          </div>
        </div>

        <Suspense
          fallback={<div className="text-text-primary text-center">{t("app.loading")}</div>}
        >
          <SearchContent />
        </Suspense>
      </main>
    </div>
  );
}
