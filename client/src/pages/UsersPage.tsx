import { useEffect, useState } from "react";
import { Link } from "react-router";
import { Plus } from "lucide-react";
import type { AdminUserDTO } from "@/api/Api";
import { api } from "@/api/client";
import { useAuth } from "@/auth/AuthContext";
import { adminErrorMessage, formatSalary, formatWeeklyHours, roleLabel } from "@/admin/users";
import { Alert, AlertDescription } from "@/components/ui/alert";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Card, CardAction, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";

export function UsersPage() {
    const { user: me } = useAuth();
    const [users, setUsers] = useState<AdminUserDTO[] | null>(null);
    const [error, setError] = useState<string | null>(null);

    useEffect(() => {
        api.userAdmin
            .userAdminGetUsers()
            .then(res => setUsers(res.data))
            .catch(err => setError(adminErrorMessage(err)));
    }, []);

    return (
        <Card className="w-full max-w-5xl">
            <CardHeader>
                <CardTitle>Brugere</CardTitle>
                <CardDescription>
                    Brugere slettes ikke. Deaktivér dem i stedet, så ferie og aktivitetslog bevares.
                </CardDescription>
                <CardAction>
                    <Button asChild>
                        <Link to="/admin/brugere/ny">
                            <Plus />
                            Opret bruger
                        </Link>
                    </Button>
                </CardAction>
            </CardHeader>
            <CardContent>
                {error && (
                    <Alert variant="destructive">
                        <AlertDescription>{error}</AlertDescription>
                    </Alert>
                )}

                {users === null && !error && <p className="text-sm text-muted-foreground">Henter brugere...</p>}

                {users && (
                    <Table>
                        <TableHeader>
                            <TableRow>
                                <TableHead>Brugernavn</TableHead>
                                <TableHead>Rolle</TableHead>
                                <TableHead>Status</TableHead>
                                <TableHead className="text-right">Arbejdstid</TableHead>
                                <TableHead className="text-right">Månedsløn</TableHead>
                                <TableHead />
                            </TableRow>
                        </TableHeader>
                        <TableBody>
                            {users.map(u => (
                                <TableRow key={u.userId} className={u.isActive ? undefined : "text-muted-foreground"}>
                                    <TableCell className="font-medium">
                                        {u.username}
                                        {u.userId === me?.userId && <span className="text-muted-foreground"> (dig)</span>}
                                    </TableCell>
                                    <TableCell>{roleLabel(u.role)}</TableCell>
                                    <TableCell>
                                        {u.isActive ? <Badge>Aktiv</Badge> : <Badge variant="outline">Deaktiveret</Badge>}
                                    </TableCell>
                                    <TableCell className="text-right">{formatWeeklyHours(u.weeklyHours)}</TableCell>
                                    <TableCell className="text-right">{formatSalary(u.monthlySalary)}</TableCell>
                                    <TableCell className="text-right">
                                        <Button asChild variant="outline" size="sm">
                                            <Link to={`/admin/brugere/${u.userId}`}>Rediger</Link>
                                        </Button>
                                    </TableCell>
                                </TableRow>
                            ))}
                        </TableBody>
                    </Table>
                )}
            </CardContent>
        </Card>
    );
}