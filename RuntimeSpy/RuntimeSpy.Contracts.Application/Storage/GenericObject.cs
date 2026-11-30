// Copyright (C) 2023-2026, RuntimeSpy
//
//  This file is part of RuntimeSpy.
//
//  RuntimeSpy is free software: you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation, either version 3 of the License, or
//  (at your option) any later version.
//
//  RuntimeSpy is distributed in the hope that it will be useful,
//  but WITHOUT ANY WARRANTY, without even the implied warranty of
//  MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the
//  GNU General Public License for more details.
//
//  You should have received a copy of the GNU General Public License
//  along with RuntimeSpy. If not, see <https://www.gnu.org/licenses/>.
//

using System;

namespace RuntimeSpy.Contracts.Application.Storage {
    public interface IGenericObjectFileSystemAccess {
        void Delete();
        void Rename(string newName);
    }

    public class GenericObject : IRsObject {
        private FileTimes fileTimes;
        private string name;
        private readonly IRsNameVerifier nv;
        private readonly bool isDirectory;
        private readonly IGenericObjectFileSystemAccess fsa;
        private bool wasDeleted;

        public GenericObject(string name, bool isDirectory, IRsNameVerifier verifier, IGenericObjectFileSystemAccess fsa) {
            nv = verifier;
            fileTimes = FileTimes.Now;
            this.name = isDirectory ? verifier.ThrowIfDirectoryNameIsIncorrect(name) : verifier.ThrowIfFileNameIsIncorrect(name);
            this.isDirectory = isDirectory;
            this.fsa = fsa;
        }

        public FileTimes FileTimes {
            get {
                this.ThrowIfDeleted();
                return fileTimes;
            }

            set {
                this.ThrowIfDeleted();
                fileTimes = value;
            }
        }

        public string Name {
            get {
                this.ThrowIfDeleted();
                return name;
            }
        }

        public bool IsGone => wasDeleted;

        public bool IsFile {
            get {
                this.ThrowIfDeleted();
                return !isDirectory;
            }
        }

        public void Delete() {
            this.ThrowIfDeleted();
            fsa.Delete();
            wasDeleted = true;
        }

        public void Rename(string newName) {
            this.ThrowIfDeleted();
            newName = isDirectory ? nv.ThrowIfDirectoryNameIsIncorrect(newName) : nv.ThrowIfFileNameIsIncorrect(newName);
            fsa.Rename(newName);
            name = newName;
        }

        public void UpdateLastRead() {
            this.ThrowIfDeleted();
            fileTimes = new(
                lastReadTime: DateTime.Now,
                lastWriteTime: fileTimes.LastWriteTime,
                createTime: fileTimes.CreateTime);
        }

        public void UpdateLastWrite() {
            this.ThrowIfDeleted();
            fileTimes = new(
                lastReadTime: fileTimes.LastReadTime,
                lastWriteTime: DateTime.Now,
                createTime: fileTimes.CreateTime);
        }
    }
}
