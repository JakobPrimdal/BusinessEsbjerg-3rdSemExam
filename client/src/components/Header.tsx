import { NavLink } from "react-router";
import { UserRole } from "@/api/Api";
import { Button } from "@/components/ui/button";
import { useAuth } from "@/auth/AuthContext";
import { ThemeToggle } from "./ThemeToggle";

const navClass = ({ isActive }: { isActive: boolean }) =>
    isActive ? "font-medium text-foreground" : "text-muted-foreground hover:text-foreground";

export function Header() {
    const { user, logout } = useAuth();
    const isAdmin = user?.role?.id === UserRole.Admin;
    const isAccountant = user?.role?.id === UserRole.Accountant;
    const isEmployee = user?.role?.id === UserRole.User;

    return (
        <header className="flex items-center justify-between gap-2 border-b px-4 py-3">
            <div className="flex items-center gap-6">
                <span className="font-semibold">Business Esbjerg - Ferie</span>

                {user && (
                    <nav className="flex items-center gap-4 text-sm">

                        {isEmployee && (
                            <>
                                <NavLink to="/hjem" className={navClass}>
                                    Min ferie
                                </NavLink>
                                <NavLink to="/ferie/anmod" className={navClass}>
                                    Anmod om ferie
                                </NavLink>
                                <NavLink to="/ferie/mine" className={navClass}>
                                    Mine anmodninger
                                </NavLink>
                                <NavLink to="/ferie/overfoersel" className={navClass}>
                                    Overfør ferie
                                </NavLink>
                            </>
                        )}
                        {isAccountant && (
                            <NavLink to="/ferie/anmodninger" className={navClass}>
                                Anmodninger
                            </NavLink>
                        )}
                        {(isEmployee || isAccountant) && (
                            <NavLink to="/ferie/kalender" className={navClass}>
                                Kalender
                            </NavLink>
                        )}
                        {isAccountant && (
                            <NavLink to="/ferie/annulleringer" className={navClass}>
                                Annulleringer
                            </NavLink>
                        )}
                        {isAccountant && (
                            <NavLink to="/ferie/overfoerselsanmodninger" className={navClass}>
                                Overførsler
                            </NavLink>
                        )}
                        {isAccountant && (
                            <NavLink to="/ferie/saldi" className={navClass}>
                                Saldi
                            </NavLink>
                        )}

                        <NavLink to="/lukkedage" className={navClass}>
                            Lukkedage
                        </NavLink>
                        {isAccountant && (
                            <NavLink to="/ferie/udloeber-snart" className={navClass}>
                                Udløber snart
                            </NavLink>
                        )}

                        {isAccountant && (
                            <NavLink to="/ferie/udloebet" className={navClass}>
                                Udløbet ferie
                            </NavLink>
                        )}
                        {isAccountant && (
                            <NavLink to="/admin/brugere" className={navClass}>
                                Arbejdstider
                            </NavLink>
                        )}
                    </nav>
                )}

                {isAdmin && (
                    <nav className="flex items-center gap-4 text-sm">
                        <NavLink to="/admin/brugere" className={navClass}>
                            Brugere
                        </NavLink>
                        <NavLink to="/admin/regler" className={navClass}>
                            Regler
                        </NavLink>
                        <NavLink to="/admin/opsigelse" className={navClass}>
                            Opsigelse
                        </NavLink>
                        <NavLink to="/admin/log" className={navClass}>
                            Aktivitetslog
                        </NavLink>

                    </nav>
                )}
            </div>
            <div className="flex items-center gap-2">
                {user && (
                    <>
                        <span className="hidden text-sm text-muted-foreground sm:inline">{user.username}</span>
                        <Button variant="outline" onClick={logout}>
                            Log ud
                        </Button>
                    </>
                )}
                <ThemeToggle />
            </div>
        </header>
    );
}