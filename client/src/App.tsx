import "./styles/globals.css";
import { BrowserRouter, Navigate, Route, Routes } from "react-router";
import { UserRole } from "@/api/Api";
import { AuthProvider } from "@/auth/AuthContext";
import { RequireRole } from "@/auth/RequireRole";
import { Header } from "@/components/Header";
import { CreateUserPage } from "@/pages/CreateUserPage";
import { LoginPage } from "@/pages/LoginPage";
import { MyBalancePage } from "@/pages/MyBalancePage";
import { RuleSetsPage } from "@/pages/RuleSetsPage";
import { CreateRuleSetPage} from "@/pages/CreateRuleSetPage";
import {RequestHolidayPage} from "@/pages/RequestHolidayPage.tsx";
import {PendingRequestsPage} from "@/pages/PendingRequestPage.tsx";
import { ActivityLogPage } from "@/pages/ActivityLogPage";
import {MyRequestsPage} from "@/pages/MyRequestPage.tsx";
import {CancellationRequestsPage} from "@/pages/CancellationRequestPage.tsx";
import {ClosedDaysPage} from "@/pages/ClosedDayPage.tsx";
import { UsersPage } from "@/pages/UsersPage";
import { EditUserPage } from "@/pages/EditUserPage";
import { ExpiredHolidayPage } from "@/pages/ExpiredHolidayPage";
import { ExpiringHolidayPage } from "@/pages/ExpiringHolidayPage";
import { TransferRequestPage } from "@/pages/TransferRequestPage";
import { PendingTransferRequestsPage } from "@/pages/PendingTransferRequestsPage";
import { EmployeeLeavePage } from "@/pages/EmployeeLeavePage";
import { EmployeeBalancesPage } from "@/pages/EmployeeBalancesPage";
import { CollegueCalendarPage } from "@/pages/CollegueCalendarPage";

export function App() {
    return (
        <BrowserRouter>
            <AuthProvider>
                <div className="min-h-screen">
                    <Header />
                    <main className="flex justify-center px-4 py-12">
                        <Routes>
                            <Route path="/" element={<LoginPage />} />
                            <Route
                                path="/hjem"
                                element={
                                    <RequireRole role={UserRole.User}>
                                        <MyBalancePage />
                                    </RequireRole>
                                }
                            />
                            <Route
                                path="/ferie/anmod"
                                element={
                                    <RequireRole role={UserRole.User}>
                                        <RequestHolidayPage />
                                    </RequireRole>
                                }
                            />
                            <Route
                                path="/ferie/mine"
                                element={
                                    <RequireRole role={UserRole.User}>
                                        <MyRequestsPage />
                                    </RequireRole>
                                }
                            />
                            <Route
                                path="/ferie/kalender"
                                element={
                                    <RequireRole role={[UserRole.User, UserRole.Accountant]}>
                                        <CollegueCalendarPage />
                                    </RequireRole>
                                }
                            />
                            <Route
                                path="/ferie/anmodninger"
                                element={
                                    <RequireRole role={UserRole.Accountant}>
                                        <PendingRequestsPage />
                                    </RequireRole>
                                }
                            />
                            <Route
                                path="/ferie/annulleringer"
                                element={
                                    <RequireRole role={UserRole.Accountant}>
                                        <CancellationRequestsPage />
                                    </RequireRole>
                                }
                            />
                            <Route
                                path="/ferie/overfoersel"
                                element={
                                    <RequireRole role={UserRole.User}>
                                        <TransferRequestPage />
                                    </RequireRole>
                                }
                            />
                            <Route
                                path="/ferie/overfoerselsanmodninger"
                                element={
                                    <RequireRole role={UserRole.Accountant}>
                                        <PendingTransferRequestsPage />
                                    </RequireRole>
                                }
                            />
                            <Route
                                path="/lukkedage"
                                element={
                                    <RequireRole>
                                        <ClosedDaysPage />
                                    </RequireRole>
                                }
                            />
                            <Route
                                path="/ferie/udloebet"
                                element={
                                    <RequireRole role={UserRole.Accountant}>
                                        <ExpiredHolidayPage />
                                    </RequireRole>
                                }
                            />
                            <Route
                                path="/ferie/saldi"
                                element={
                                    <RequireRole role={UserRole.Accountant}>
                                        <EmployeeBalancesPage />
                                    </RequireRole>
                                }
                            />
                            <Route
                                path="/ferie/udloeber-snart"
                                element={
                                    <RequireRole role={UserRole.Accountant}>
                                        <ExpiringHolidayPage />
                                    </RequireRole>
                                }
                            />
                            <Route
                                path="/admin/brugere"
                                element={
                                    <RequireRole role={[UserRole.Admin, UserRole.Accountant]}>
                                        <UsersPage />
                                    </RequireRole>
                                }
                            />
                            <Route
                                path="/admin/brugere/ny"
                                element={
                                    <RequireRole role={UserRole.Admin}>
                                        <CreateUserPage />
                                    </RequireRole>
                                }
                            />
                            <Route
                                path="/admin/brugere/:userId"
                                element={
                                    <RequireRole role={[UserRole.Admin, UserRole.Accountant]}>
                                        <EditUserPage />
                                    </RequireRole>
                                }
                            />
                            <Route
                                path="/admin/regler"
                                element={
                                    <RequireRole role={UserRole.Admin}>
                                        <RuleSetsPage />
                                    </RequireRole>
                                }
                            />
                            <Route
                                path="/admin/regler/ny"
                                element={
                                    <RequireRole role={UserRole.Admin}>
                                        <CreateRuleSetPage />
                                    </RequireRole>
                                }
                            />
                            <Route
                                path="/admin/opsigelse"
                                element={
                                    <RequireRole role={UserRole.Admin}>
                                        <EmployeeLeavePage />
                                    </RequireRole>
                                }
                            />
                            <Route
                                path="/admin/log"
                                element={
                                    <RequireRole role={UserRole.Admin}>
                                        <ActivityLogPage />
                                    </RequireRole>
                                }
                            />
                            <Route path="*" element={<Navigate to="/" replace />} />
                        </Routes>
                    </main>
                </div>
            </AuthProvider>
        </BrowserRouter>
    );
}

export default App;